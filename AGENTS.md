# AGENTS.md

## Propósito
App de registro y gestión de gastos e ingresos personales, cargados por formulario, con un dashboard para visualizarlos.

## Stack
- Backend: .NET 10 (SDK 10.0.301), Entity Framework Core 9.0.18 + Pomelo.MySQL 9.0.0
- Frontend: React 19 + Vite, Node 24 + pnpm
- Base de datos: MySQL 8.4.5 local, puerto 3306, schema `gestiongastos`
- Testing: xUnit en backend, Vitest en frontend

> EF Core queda en 9.x a propósito: Pomelo todavía no publicó provider para EF Core 10.
> El `TargetFramework` sí es `net10.0`.

## Cómo correr

**Correr todo desde Windows (PowerShell), no desde WSL.** El proyecto vive en el
filesystem de Windows; un `pnpm install` hecho desde WSL genera symlinks que
`node.exe` no puede resolver y el dev server no arranca. Si pasa: borrar
`node_modules` y reinstalar desde PowerShell.

Backend (`/backend/GestionGastos.Api`):
```
dotnet restore
dotnet run          # http://localhost:5157
dotnet test
```

Frontend (`/frontend`):
```
pnpm install
pnpm dev            # http://localhost:5173
pnpm test
```

Smoke checks: `/health` (no toca la base) y `/health/db` (verifica MySQL).

### Si trabajás desde WSL

El proyecto vive en el filesystem de Windows y las herramientas son binarios Windows
(`dotnet.exe`, `mysql.exe`). Tres cosas que no son obvias:

- **`127.0.0.1` no es el mismo host.** Desde WSL, `localhost` es el loopback de WSL, no el
  de Windows: un `curl http://localhost:5157/health` da vacío aunque la API esté andando.
  Usar `curl.exe` (proceso Windows) o la IP del host (`ip route show default`).
- **Las variables de entorno no cruzan.** `ASPNETCORE_ENVIRONMENT=Development dotnet.exe run`
  no la propaga al proceso Windows. Pasarla como argumento:
  `dotnet run --no-launch-profile -- --environment Development`. Sin `Development` no se
  cargan los user-secrets y el arranque falla por cadena de conexión ausente.
- **`dotnet.exe` emite CRLF.** Parsear su salida en bash requiere `tr -d '\r'`.

### Mirar la interfaz de verdad

Varias cosas no se ven compilando: campos de 1000 px de ancho, tablas que desbordan en 390 px,
un gráfico dibujado a medias. Para verlas hace falta el navegador.

Como Vite escucha solo en el loopback de Windows, el driver corre con `node.exe` contra
Chrome en modo headless por CDP:

```
"/mnt/c/Program Files/Google/Chrome/Application/chrome.exe" --headless=new \
  --remote-debugging-port=9222 --user-data-dir=<perfil temporal> about:blank &
node.exe capturar.mjs .
```

jsdom no implementa `ResizeObserver`, que Recharts necesita para medirse: sin el stub de
`src/tests/setup.ts`, todo el Resumen falla al renderizar con un error que oculta la causa.

### Migraciones

`dotnet-ef` está fijado como herramienta local en `backend/dotnet-tools.json` (9.0.18, igual
que EF Core). Se invoca `dotnet dotnet-ef ...` desde `backend/`.

**Orden de columnas en los índices**: las igualdades van antes que los rangos. El índice del
dashboard tenía `Fecha` (rango) antes que `Tipo` (igualdad) y MySQL lo descartaba entero,
eligiendo escaneo completo de tabla. Verificarlo con `EXPLAIN`, no con el reloj: con pocas
filas un escaneo también es rápido.

**No usar `HasColumnType("char(n)")`**: EF Core 9.0.18 con Pomelo 9.0.0 falla con un
`NullReferenceException` en `FindCollectionMapping` al construir el modelo, tanto al generar
la migración como al leer el snapshot. Usar `HasMaxLength(n)` y dejar `varchar`.

## Configuración local
La cadena de conexión va en user-secrets, nunca en `appsettings`:
```
dotnet user-secrets set "ConnectionStrings:MySql" "Server=127.0.0.1;Port=3306;Database=gestiongastos;User Id=gestiongastos_app;Password=..."
```
La plantilla está en `appsettings.Development.example.json`. Para crear la base y
el usuario desde cero: `backend/db/001-crear-base-y-usuario.sql`.

## Qué NO hacer
- No guardar contraseñas en texto plano: deben almacenarse con hash seguro (bcrypt/argon2) (RNF-03).
- No commitear credenciales: ni en `appsettings*.json` ni en los `.sql` de `backend/db/`.
- No correr `pnpm install` desde WSL (ver arriba).

# Fase 1 — Quickstart y validación: Gestión de Gastos Personales

**Feature**: `001-gestion-gastos` | **Fecha**: 2026-08-15 | **Plan**: [plan.md](./plan.md)

Guía para levantar la aplicación y comprobar de punta a punta que la feature funciona.
No contiene código de implementación: eso va en `tasks.md` y en la fase de implementación.
Los contratos están en [`contracts/openapi.yaml`](./contracts/openapi.yaml) y el esquema en
[`data-model.md`](./data-model.md).

---

## Prerrequisitos

- .NET SDK 10.0.301
- Node 24 con pnpm
- MySQL 8.4.5 corriendo en `127.0.0.1:3306`

> **Correr todo desde Windows (PowerShell), no desde WSL.** Un `pnpm install` hecho desde
> WSL genera symlinks que `node.exe` no resuelve. Si ya pasó: borrar `node_modules` y
> reinstalar desde PowerShell.

---

## Puesta en marcha

### 1. Base de datos

```powershell
mysql -u root -p < backend\db\001-crear-base-y-usuario.sql
```

Crea el schema `gestiongastos` y el usuario `gestiongastos_app`. El script lleva un
placeholder de contraseña: nunca se commitea la real (Principio IV).

### 2. Backend

```powershell
cd backend\GestionGastos.Api
dotnet user-secrets set "ConnectionStrings:MySql" "Server=127.0.0.1;Port=3306;Database=gestiongastos;User Id=gestiongastos_app;Password=<la que pusiste>"
dotnet restore
dotnet ef database update    # migraciones + seed de monedas y categorías predefinidas
dotnet run                   # http://localhost:5157
```

### 3. Frontend

```powershell
cd frontend
pnpm install
pnpm dev                     # http://localhost:5173
```

### 4. Smoke checks

```powershell
curl http://localhost:5157/health       # no toca la base
curl http://localhost:5157/health/db    # verifica MySQL
```

Ambos deben devolver `{"estado":"ok"}`. Si el segundo falla, el problema es la cadena de
conexión o el servicio de MySQL, no la aplicación.

---

## Escenarios de validación

Cada escenario es ejecutable a mano y corresponde a una historia de la spec. En la columna
de la izquierda va el AC que verifica.

### V-01 — Cuenta propia y datos privados (US1)

| Paso | AC |
|---|---|
| Registrarse con un email nuevo y una contraseña de 8 caracteres; iniciar sesión | AC-01, AC-03, FR-037 |
| Repetir el alta con el mismo email en MAYÚSCULAS y con un espacio al final → rechazado, sigue habiendo una sola cuenta | AC-02, FR-040 |
| Intentar el alta con una contraseña de 7 caracteres → rechazada con motivo; con 128 se acepta, con 129 se rechaza | FR-037 |
| Iniciar sesión con contraseña incorrecta → rechazo; probar con un email no registrado → **el mismo** mensaje | AC-04, FR-043 |
| Fallar el login 5 veces seguidas y probar una sexta con la contraseña **correcta** → rechazado, y sigue rechazando 15 min | AC-54, FR-047 |
| Con la cookie borrada, pedir `GET /api/movimientos` → `401`, y la UI redirige a login | AC-05 |
| Cerrar sesión y reutilizar la cookie anterior → `401` | AC-09, FR-005 |
| `SELECT HashContrasena FROM Usuarios` → un hash Argon2id, ninguna contraseña legible | AC-35, SC-006 |

**Aislamiento (Principio I, no negociable)** — con dos cuentas A y B, cada una con
movimientos y una categoría propia:

| Paso | AC |
|---|---|
| Con sesión de A, listar y abrir el dashboard → solo datos de A | AC-06 |
| Con sesión de A, `GET/PUT/DELETE /api/movimientos/{id de B}` → `404` idéntico al de un id inexistente, y el movimiento de B sin cambios | AC-07, FR-004 |
| Con sesión de A, `PUT/DELETE /api/categorias/{id de B}` → `404`, categoría de B sin cambios | US1 esc. 8 |
| Con sesión de A, crear un movimiento mandando `usuarioId` de B en el cuerpo → queda en A y el listado de B no cambia | AC-08 |

### V-02 — Registrar en segundos (US2)

| Paso | AC |
|---|---|
| Abrir el formulario recién logueado: tipo en "gasto", fecha con hoy, moneda con la predeterminada, y el selector ofrece solo categorías de gasto | AC-10, AC-17, AC-38, FR-044 |
| Cambiar el tipo a "ingreso" → el selector pasa a categorías de ingreso | FR-044 |
| Cargar **solo** monto y categoría y guardar → queda registrado con hoy y la moneda predeterminada | AC-17, AC-38, SC-004 |
| Registrar un gasto eligiendo la moneda no predeterminada → queda y se muestra en esa moneda | AC-15, AC-37 |
| Guardar con monto vacío, `0`, `-5` y `10.999` en una moneda de 2 decimales → cada uno rechazado con motivo, sin crear nada | AC-18, FR-022 |
| Guardar `9999999999999.99` (13 enteros) → aceptado; con un entero más → rechazado | FR-017 |
| Guardar sin categoría → rechazado | AC-40 |
| Guardar con `monedaCodigo: "XYZ"` → rechazado | AC-39 |
| Guardar con nota de 120 caracteres → aceptada; con 121 → rechazada | AC-50, AC-52 |
| Guardar con nota de solo espacios → se guarda sin nota, sin error | AC-51 |
| Guardar con fecha de mañana → rechazado con motivo | FR-045 |
| Recorrer y enviar el formulario **solo con el teclado**: se completa y guarda; cada control tiene foco visible y etiqueta | AC-55, FR-048 |
| `INSERT` de una moneda nueva en la tabla `Monedas` (sin tocar código ni reiniciar el frontend) → aparece en el selector y permite registrar con ella | AC-49, SC-008 |

### V-03 — Consultar y corregir (US3)

| Paso | AC |
|---|---|
| Abrir el listado sin filtros → solo movimientos del mes actual, gastos e ingresos | AC-22, AC-25 |
| Filtrar por un rango de fechas → solo los de ese rango, extremos incluidos; probar un rango de un solo día | AC-26 |
| Filtrar por categoría y quitar el filtro | AC-23, AC-24 |
| Cargar dos movimientos del mismo monto en distinta moneda → cada fila indica su moneda; filtrar por una y quitar el filtro | AC-44, AC-45 |
| Filtrar con `desde` posterior a `hasta` → rechazo con motivo, no una lista vacía muda | Edge case |
| Editar el monto de un movimiento → el listado muestra el nuevo | AC-19 |
| Cambiar categoría y fecha → aparece solo si la fecha nueva cae en el período filtrado | AC-20 |
| Editar y borrar la nota | AC-53 |
| Eliminar un movimiento → pide confirmación explícita; cancelar lo deja, confirmar lo saca | AC-21, FR-046 |
| Cargar 120 movimientos, varios en la misma fecha → la página 1 trae los 50 más recientes y el total 120; recorrer las 3 páginas sin repetidos ni faltantes | FR-038, FR-041 |
| Estando en la página 3, cambiar un filtro → vuelve a la página 1; navegar entre páginas mantiene los filtros | FR-038 |
| Dar de baja una categoría usada, editar solo el monto de ese movimiento → se acepta y conserva la categoría; intentar asignarle otra categoría inactiva → se rechaza | FR-049 |

### V-04 — Entender en qué se va la plata (US4)

Precondición: gastos e ingresos conocidos en dos monedas y varias categorías, para poder
comparar contra sumas calculadas a mano.

| Paso | AC |
|---|---|
| Abrir el dashboard → el total de cada categoría es la suma exacta de sus gastos, representado gráficamente | AC-27 |
| Verificar el balance de cada moneda = ingresos − gastos de esa moneda | AC-28 |
| Con gastos de dos monedas en una misma categoría → un total por moneda, ninguno mezclado | AC-41, AC-42, SC-007 |
| Aplicar un rango de fechas → totales y balances recalculados solo con ese rango | AC-29 |
| Filtrar por una moneda y quitar el filtro | AC-46 |
| Entrar a la pantalla principal → total ingresado y gastado del mes por moneda, coincidentes con el dashboard filtrado por el mes actual | AC-30, AC-43 |
| Editar el monto de un movimiento, cambiar su categoría, cambiar su moneda y eliminarlo → los totales siguen cada cambio, y el monto migra entre categorías y entre monedas | AC-19, AC-20, AC-21, AC-47 |
| Con una cuenta sin movimientos en el período → ceros por moneda, gráfico "sin datos", **cero** mensajes de error | AC-31, SC-009 |
| Recorrer el gráfico → cada categoría es identificable por su nombre y su total en texto, sin depender del color ni de pasar el mouse | AC-27, FR-050 |

### V-05 — Personalizar la categorización (US5)

| Paso | AC |
|---|---|
| Crear una categoría propia de tipo gasto → aparece en el selector de gastos y no en el de otra cuenta | AC-12 |
| Usarla en un movimiento y renombrarla → listado y dashboard muestran el nombre nuevo | AC-13 |
| Darla de baja (con confirmación explícita) → deja de ofrecerse, pero los movimientos siguen mostrando su nombre y sumando en el dashboard | AC-14, FR-046 |
| Intentar renombrar o eliminar una categoría predefinida → rechazado, queda sin cambios | AC-11 |
| Crear dos categorías propias del mismo tipo con el mismo nombre → la segunda se rechaza; la misma repetición en otra cuenta sí se permite | Supuesto de la spec |

### V-06 — Rendimiento y sesión

| Paso | AC |
|---|---|
| Sembrar 1000 movimientos y medir el dashboard sobre 100 ejecuciones → p95 < 2 s | AC-32, SC-001 |
| Sembrar 10 000 y repetir → p95 < 4 s | AC-33, SC-002 |
| Medir 100 guardados desde confirmar hasta ver el movimiento → p95 < 1 s | AC-34, SC-003 |
| Adelantar `ExpiraEn` de la sesión más de 24 h y pedir una pantalla → exige autenticarse de nuevo | AC-36, SC-010 |
| Operar cerca de medianoche con `X-Client-Timezone` de una zona en el día anterior → la fecha por defecto es la del usuario, no la del servidor, y cae en el mes que muestran listado y resumen | FR-039 |

### V-07 — Seguridad de sesión y presentación

Cubre los requerimientos derivados del análisis de consistencia del 2026-08-15.

| Paso | FR |
|---|---|
| Inspeccionar la cookie `gg_sesion` tras el login → `HttpOnly` y `SameSite=Strict`; fuera de desarrollo local, además `Secure` | FR-055 |
| Desde una página servida en otro origen, lanzar un `POST` a `/api/movimientos` con la sesión abierta → rechazado con `403`, sin crear nada; repetir contra `/api/auth/login` → también rechazado | FR-056 |
| Guardar un movimiento con éxito → aparece una confirmación visible, y el formulario queda con monto y nota vacíos conservando tipo, fecha, moneda y categoría | FR-052 |
| Enviar el formulario con monto y nota inválidos a la vez → cada motivo aparece junto a su campo | FR-052, FR-022 |
| Vencer la sesión con un formulario completo y guardar → exige autenticarse y, al volver, los datos tipeados siguen ahí | FR-053 |
| Cortar la API y abrir listado y dashboard → informan la falla y ofrecen reintentar, sin parecer un período vacío; mientras cargan, lo indican | FR-054 |
| Autenticarse → aterriza en la pantalla principal; desde ahí se alcanzan listado, dashboard, categorías, alta y cierre de sesión | FR-060 |
| Abrir el dashboard con una moneda en balance negativo → categorías ordenadas por total descendente y el signo visible sin depender del color | FR-059 |
| Cargar una nota con contenido tipo `<b>hola</b>` → se muestra como texto, no interpretado | FR-061 |
| Agregar al catálogo una moneda de 0 decimales y registrar un movimiento → se muestra sin centavos en listado, dashboard y resumen | FR-051, SC-008 |
| Con 10 000 movimientos del monto máximo en una categoría → el total del dashboard se muestra completo, sin desborde ni redondeo | FR-057 |
| Toda la interfaz y los mensajes de error en español | FR-058 |

---

## Suites automatizadas

```powershell
cd backend\GestionGastos.Api  ; dotnet test    # xUnit
cd frontend                   ; pnpm test      # Vitest
```

Ambas deben pasar antes de mergear (constitución, "Verde antes de mergear"). Los tests de
integración corren contra MySQL real en el schema `gestiongastos_test`; la cadena va en
`ConnectionStrings:MySqlTest` por user-secrets del proyecto de tests o por variable de
entorno. Ver D-11 en [`research.md`](./research.md).

Dos suites son obligatorias por constitución y no pueden faltar:

- **Aislamiento** (Principio I): por cada endpoint que toca datos de usuario, un test con
  dos usuarios que verifica el `404` y que el recurso ajeno quedó sin cambios.
- **Dos monedas** (Principio V): por cada cálculo de total, subtotal o balance, un test con
  movimientos en dos monedas que verifica que ningún resultado las mezcla.

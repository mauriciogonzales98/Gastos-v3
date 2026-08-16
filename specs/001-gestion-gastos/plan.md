# Implementation Plan: Gestión de Gastos Personales

**Branch**: `001-gestion-gastos` | **Date**: 2026-08-15 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/001-gestion-gastos/spec.md`

## Summary

Aplicación web de finanzas personales con cuentas aisladas entre sí: cada usuario registra
gastos e ingresos por formulario (monto, moneda, categoría, fecha y nota opcional), los
consulta en un listado paginado y filtrable, los corrige o elimina, y los analiza en un
dashboard con gastos por categoría y balance por moneda. Sin conversión de divisas: todo
total agrega montos de una sola moneda.

**Enfoque técnico**: API REST en .NET 10 con Minimal APIs organizadas por feature, EF Core
9 + Pomelo sobre MySQL 8.4.5, y SPA React 19 + Vite. La sesión es una cookie opaca
`HttpOnly` respaldada por una tabla de sesiones en la base (permite invalidar en el
servidor al cerrar sesión, FR-005, y expiración deslizante de 24 h, FR-036). El
aislamiento por usuario (Principio I) se implementa con un *global query filter* de EF Core
sobre el `UsuarioId` de la sesión activa, nunca sobre un dato del cliente. Los montos se
persisten como `DECIMAL(17,4)` y todos los totales se agregan en SQL (Principio V). El
catálogo de monedas es dato en tabla —incluida su cantidad de decimales—, de modo que
sumar una moneda no toca código (FR-012, SC-008).

## Technical Context

**Language/Version**: C# 14 / .NET 10 (`net10.0`, SDK 10.0.301) en backend; TypeScript 5.x
sobre Node 24 con pnpm en frontend.

**Primary Dependencies**:

- Backend: ASP.NET Core Minimal APIs, EF Core 9.0.18, Pomelo.EntityFrameworkCore.MySql
  9.0.0, `Konscious.Security.Cryptography.Argon2` (hash de contraseñas, FR-035).
- Frontend: React 19, Vite, React Router, TanStack Query (estado de servidor), Recharts
  (gráfico de gastos por categoría, FR-028).

**Storage**: MySQL 8.4.5 local, puerto 3306, schema `gestiongastos`. Schema de tests:
`gestiongastos_test`. Migraciones con EF Core.

**Testing**: xUnit + `WebApplicationFactory` contra MySQL real para tests de integración y
de aislamiento; xUnit puro para validadores de dominio. Vitest + Testing Library en
frontend.

**Target Platform**: navegador de escritorio moderno contra API local. Los comandos se
corren desde Windows (PowerShell), no desde WSL.

**Project Type**: aplicación web (backend API + frontend SPA).

**Performance Goals**: dashboard p95 < 2 s con 1000 movimientos (SC-001) y < 4 s con 10 000
(SC-002); confirmación de guardado p95 < 1 s (SC-003).

**Constraints**: sin conversión entre monedas (FR-033); montos en decimal exacto, con
agregados que exceden el límite del movimiento individual (FR-057); sesión que expira a las
24 h de inactividad (FR-036) y viaja por canal cifrado fuera de desarrollo local (FR-055);
toda operación mutante verifica el origen de la petición (FR-056); listado paginado desde el
servidor de a 50 (FR-038); formulario de registro operable íntegramente con teclado y
contraste AA (FR-048).

**Scale/Scope**: hasta 10 000 movimientos por usuario; 5 historias de usuario; 13 rutas con
18 operaciones; 5 pantallas (registro/login, alta-edición de movimiento, listado, dashboard,
categorías).

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principio | Gate | Evaluación inicial (pre-research) | Re-evaluación (post-diseño Fase 1) |
|---|---|---|---|
| **I. Privacidad y aislamiento (NO NEGOCIABLE)** | Toda consulta filtra por el usuario de la sesión; recurso ajeno indistinguible de inexistente; toda pantalla exige sesión; test de aislamiento entre dos usuarios | ✅ PASS — el diseño toma `UsuarioId` del ticket de sesión, nunca del cuerpo del request (FR-004) | ✅ PASS — `HasQueryFilter` por `UsuarioId` en `Movimiento` y `Categoria`; los contratos devuelven `404` uniforme ante recurso ajeno; `contracts/openapi.yaml` no expone ningún campo `usuarioId` de entrada; test de aislamiento obligatorio por cada endpoint que toca datos de usuario. **Re-evaluado el 2026-08-15**: FR-055 y FR-056 extienden el principio al transporte y al origen de la petición (D-12) |
| **II. Registro sin fricción** | Solo monto, moneda, categoría y fecha; fecha y moneda con default; ningún campo libre obligatorio | ✅ PASS — la nota es opcional (FR-019) | ✅ PASS — `POST /api/movimientos` acepta `fecha` y `monedaCodigo` ausentes y los resuelve a hoy-local y a la moneda predeterminada; ningún campo agregado al camino de carga rápida |
| **III. El PRD define el alcance (NO NEGOCIABLE)** | Todo lo implementado traza a un RF/AC; "Fuera de Alcance" es vinculante | ✅ PASS — la spec ya cita RF/AC en cada requerimiento | ✅ PASS — el diseño no agrega entidades ni endpoints fuera de los FR; sin recuperación de contraseña, sin exportación, sin adjuntos, sin conversión de divisas |
| **IV. Secretos fuera del repositorio** | Cadenas y claves en user-secrets/env; `.sql` versionados sin credenciales | ✅ PASS — ya establecido en AGENTS.md | ✅ PASS — `ConnectionStrings:MySql` por user-secrets; los parámetros de Argon2 son constantes públicas, no secretos; `001-crear-base-y-usuario.sql` usa placeholder de contraseña |
| **V. Integridad de importes y monedas** | Un total = una moneda; decimal exacto; decimales y monedas son dato; totales agregados en la base | ✅ PASS — FR-033 y FR-011 lo exigen | ✅ PASS — `DECIMAL(17,4)`; `Moneda.Decimales` es columna, no constante; `GROUP BY monedaCodigo` en todas las agregaciones; los DTO de dashboard son colecciones por moneda, no un escalar consolidado. **Re-evaluado el 2026-08-15**: FR-051 lleva la regla "los decimales son dato" también a la presentación, con su test de dos monedas en T132; FR-057 cubre el desborde del agregado |

**Resultado**: sin violaciones. Complexity Tracking se completa solo por las tres
dependencias nuevas de infraestructura, según exige la sección "Restricciones Técnicas".

**Re-evaluación del 2026-08-15**: tras el análisis de consistencia la spec pasó de 48 a 61
requerimientos funcionales. Los cinco principios siguen sin violaciones. La única deuda de
trazabilidad del Principio III son FR-055 y FR-056, que no derivan de un RF del PRD sino del
Principio I; queda registrada como decisión consciente en la nota de trazabilidad de
`spec.md`.

## Project Structure

### Documentation (this feature)

```text
specs/001-gestion-gastos/
├── plan.md              # Este archivo
├── research.md          # Fase 0
├── data-model.md        # Fase 1
├── quickstart.md        # Fase 1
├── contracts/           # Fase 1
│   ├── README.md
│   └── openapi.yaml
├── checklists/          # ya existentes (money, requirements, security, ux)
└── tasks.md             # Fase 2 (/speckit-tasks — no lo crea este comando)
```

### Source Code (repository root)

```text
backend/
├── GestionGastos.Api/
│   ├── Program.cs                      # composición, middleware, mapeo de endpoints
│   ├── Dominio/                        # entidades y reglas puras
│   │   ├── Usuario.cs
│   │   ├── Sesion.cs
│   │   ├── Categoria.cs
│   │   ├── Moneda.cs
│   │   ├── Movimiento.cs
│   │   └── TipoMovimiento.cs
│   ├── Datos/
│   │   ├── GestionGastosDbContext.cs   # global query filters por usuario
│   │   ├── Configuraciones/            # IEntityTypeConfiguration por entidad
│   │   ├── Seed/                       # monedas y categorías predefinidas
│   │   └── Migrations/
│   ├── Features/                       # cada archivo expone Map…Endpoints()
│   │   ├── Auth/                       # registro, login, logout, me
│   │   ├── Monedas/
│   │   ├── Categorias/
│   │   ├── Movimientos/                # endpoints + ConsultaDeMovimientos.cs
│   │   ├── Dashboard/                  # endpoints + ConsultaDeTotales.cs
│   │   └── Salud/                      # /health y /health/db
│   ├── Seguridad/
│   │   ├── HasheadorContrasena.cs      # Argon2id
│   │   ├── AlmacenDeSesiones.cs        # ITicketStore sobre MySQL
│   │   ├── ContextoDeUsuario.cs        # UsuarioId de la sesión activa
│   │   ├── ControlDeIntentos.cs        # bloqueo 5/15 min (FR-047)
│   │   └── OrigenDeLaPeticion.cs       # rechazo de peticiones de terceros (FR-056)
│   ├── Comun/
│   │   ├── ZonaHorariaDelCliente.cs    # header X-Client-Timezone → hoy local
│   │   ├── ValidacionDeMonto.cs        # decimales por moneda, 13 enteros
│   │   └── Problemas.cs                # ProblemDetails uniformes
│   ├── appsettings.json
│   └── appsettings.Development.example.json
├── GestionGastos.Api.Tests/
│   ├── Aislamiento/                    # Principio I: dos usuarios
│   ├── Integracion/                    # endpoints contra MySQL de test
│   ├── Rendimiento/                    # SC-001 a SC-003
│   └── Unitarios/                      # validaciones de monto, fecha, email
└── db/
    └── 001-crear-base-y-usuario.sql

frontend/
├── src/
│   ├── main.tsx
│   ├── App.tsx                         # router + rutas protegidas
│   ├── api/                            # cliente HTTP y hooks de TanStack Query
│   ├── comun/                          # formatoDeMonto.ts (FR-051)
│   ├── componentes/                    # SelectorMoneda, SelectorCategoria, etc.
│   ├── paginas/
│   │   ├── Login.tsx
│   │   ├── Registro.tsx
│   │   ├── Inicio.tsx                  # resumen del mes (FR-032)
│   │   ├── Movimientos.tsx             # listado + filtros + paginación
│   │   ├── MovimientoFormulario.tsx    # alta y edición
│   │   ├── Dashboard.tsx
│   │   └── Categorias.tsx
│   └── tests/                          # Vitest
├── index.html
├── vite.config.ts
└── package.json
```

**Structure Decision**: aplicación web con dos proyectos, tal como declara `AGENTS.md`:
`backend/GestionGastos.Api` (más `GestionGastos.Api.Tests` como proyecto hermano) y
`frontend`. El backend agrupa por *feature* en lugar de por capa técnica: cada carpeta de
`Features/` contiene sus endpoints, DTO y validaciones, y comparte `Dominio/`, `Datos/`,
`Seguridad/` y `Comun/`. No se introduce una capa de repositorios sobre EF Core: el
`DbContext` ya es la unidad de trabajo y agregar otra indirección no aporta nada
verificable contra los FR.

## Complexity Tracking

> Sin violaciones de la constitución. La tabla registra únicamente las dependencias de
> infraestructura nuevas, cuya justificación exige la sección "Restricciones Técnicas y de
> Seguridad".

| Violation | Why Needed | Simpler Alternative Rejected Because |
|-----------|------------|-------------------------------------|
| Dependencia nueva: `Konscious.Security.Cryptography.Argon2` | FR-035 y el Principio IV exigen bcrypt o argon2 explícitamente | `Microsoft.AspNetCore.Identity.PasswordHasher` usa PBKDF2, que la constitución no admite. `BCrypt.Net-Next` trunca la entrada a 72 bytes, incompatible con contraseñas de hasta 128 caracteres (FR-037): dos contraseñas distintas que comparten los primeros 72 bytes serían la misma |
| Dependencia nueva: `Recharts` (frontend) | FR-028 / AC-27 exigen que los gastos por categoría estén "representados gráficamente" | Dibujar el gráfico a mano en SVG obliga a resolver ejes, leyenda, tooltips, estados sin datos (AC-31) y contraste AA (FR-048) sin ganancia funcional |
| Dependencia nueva: `TanStack Query` (frontend) | El listado, el dashboard y el resumen comparten filtros, paginación, caché e invalidación tras cada alta/edición/borrado (AC-19, AC-21, AC-47) | Manejar `fetch` + `useState` a mano en cinco pantallas duplica la lógica de invalidación; olvidarla en una sola pantalla produce totales desactualizados, que es justo lo que el Principio V busca evitar |

## Fases ejecutadas

- **Fase 0 — Investigación**: [`research.md`](./research.md). 11 decisiones tomadas; 0
  `NEEDS CLARIFICATION` abiertos.
- **Fase 1 — Diseño**: [`data-model.md`](./data-model.md),
  [`contracts/openapi.yaml`](./contracts/openapi.yaml),
  [`quickstart.md`](./quickstart.md).
- **Fase 2 — Tareas**: pendiente, la genera `/speckit-tasks`.

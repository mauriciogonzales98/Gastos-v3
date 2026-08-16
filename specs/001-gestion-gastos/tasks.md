---

description: "Task list for feature implementation"
---

# Tasks: Gestión de Gastos Personales

**Input**: Design documents from `/specs/001-gestion-gastos/`

**Prerequisites**: [plan.md](./plan.md), [spec.md](./spec.md), [research.md](./research.md),
[data-model.md](./data-model.md), [contracts/openapi.yaml](./contracts/openapi.yaml),
[quickstart.md](./quickstart.md)

**Tests**: incluidos y **obligatorios**. No es una opción de esta feature: la constitución
del proyecto establece que "los AC del PRD son la definición de hecho", que toda feature que
toque datos de usuario lleva test de aislamiento (Principio I) y que toda feature que toque
importes lleva test con dos monedas (Principio V).

**Organization**: agrupadas por historia de usuario, en orden de prioridad (P1 → P5). Cada
fase es un incremento entregable y verificable por sí solo.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: puede correr en paralelo (archivo distinto, sin dependencias pendientes)
- **[Story]**: US1…US5, según spec.md
- Toda tarea indica su ruta de archivo exacta

## Path Conventions

Aplicación web con dos proyectos, según `plan.md`:

- Backend: `backend/GestionGastos.Api/`, tests en `backend/GestionGastos.Api.Tests/`
- Frontend: `frontend/src/`, tests en `frontend/src/tests/`
- Scripts de base: `backend/db/`

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: crear el esqueleto de los dos proyectos y su configuración local.

- [X] T001 Crear la solución y el proyecto de API `net10.0` en `backend/GestionGastos.Api/GestionGastos.Api.csproj`, con `backend/GestionGastos.slnx` referenciándolo (formato de solución de .NET 10)
- [X] T002 Crear el proyecto de tests xUnit en `backend/GestionGastos.Api.Tests/GestionGastos.Api.Tests.csproj`, con referencia al proyecto de API y a `Microsoft.AspNetCore.Mvc.Testing`
- [X] T003 Agregar los paquetes NuGet en `backend/GestionGastos.Api/GestionGastos.Api.csproj`: `Microsoft.EntityFrameworkCore` 9.0.18, `Microsoft.EntityFrameworkCore.Design` 9.0.18, `Pomelo.EntityFrameworkCore.MySql` 9.0.0 y `Konscious.Security.Cryptography.Argon2` (ver D-02 en research.md)
- [X] T004 Inicializar el frontend React 19 + Vite + TypeScript en `frontend/`, con `react-router`, `@tanstack/react-query` y `recharts` declarados en `frontend/package.json`, y Vitest + Testing Library como devDependencies
- [X] T005 [P] Configurar formato y linting en `.editorconfig` (raíz), `frontend/eslint.config.js` y `frontend/.prettierrc`
- [X] T006 [P] Crear `backend/GestionGastos.Api/appsettings.json` y `backend/GestionGastos.Api/appsettings.Development.example.json` con la clave `ConnectionStrings:MySql` en placeholder — sin credenciales reales (Principio IV)
- [X] T007 [P] Escribir el script de creación de base y usuario en `backend/db/001-crear-base-y-usuario.sql`, creando el schema `gestiongastos`, el schema `gestiongastos_test` y el usuario `gestiongastos_app`, con la contraseña como placeholder
- [X] T008 [P] Crear `.gitignore` en la raíz cubriendo `bin/`, `obj/`, `node_modules/`, `dist/` y `appsettings.Development.json`

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: dominio, persistencia, aislamiento por usuario y andamiaje de tests. Todo lo
de acá lo necesitan las cinco historias.

**⚠️ CRITICAL**: ninguna historia puede empezar hasta que esta fase esté completa.

- [X] T009 [P] Definir el enum `TipoMovimiento` (1 = Gasto, 2 = Ingreso) en `backend/GestionGastos.Api/Dominio/TipoMovimiento.cs`
- [X] T010 [P] Definir la entidad `Usuario` (Id, Email, HashContrasena, IntentosFallidos, BloqueadoHasta, CreadoEn) en `backend/GestionGastos.Api/Dominio/Usuario.cs` según data-model.md
- [X] T011 [P] Definir la entidad `Sesion` (Id, UsuarioId, Ticket, ExpiraEn, UltimoAccesoEn) en `backend/GestionGastos.Api/Dominio/Sesion.cs`
- [X] T012 [P] Definir la entidad `Moneda` (Codigo, NombreParaMostrar, Decimales, EsPredeterminada) en `backend/GestionGastos.Api/Dominio/Moneda.cs`
- [X] T013 [P] Definir la entidad `Categoria` (Id, UsuarioId anulable, Nombre, Tipo, Activa) en `backend/GestionGastos.Api/Dominio/Categoria.cs`
- [X] T014 [P] Definir la entidad `Movimiento` (Id, UsuarioId, Tipo, Monto, MonedaCodigo, CategoriaId, Fecha como `DateOnly`, Nota, CreadoEn, ActualizadoEn) en `backend/GestionGastos.Api/Dominio/Movimiento.cs`
- [X] T015 Implementar `IContextoDeUsuario` y `ContextoDeUsuario`, que resuelve el `UsuarioId` desde el ticket de sesión y nunca desde el request, en `backend/GestionGastos.Api/Seguridad/ContextoDeUsuario.cs`
- [X] T016 Crear `GestionGastosDbContext` con los global query filters de aislamiento en `backend/GestionGastos.Api/Datos/GestionGastosDbContext.cs`: `Movimiento` filtrado por `UsuarioId == contexto.UsuarioId`, `Categoria` por `UsuarioId == null || UsuarioId == contexto.UsuarioId` (D-04, D-10)
- [X] T017 [P] Configurar `Usuario` y `Sesion` en `backend/GestionGastos.Api/Datos/Configuraciones/UsuarioConfiguracion.cs` y `SesionConfiguracion.cs`: índice único de email con colación `utf8mb4_0900_as_cs`, FK con cascada, índices de `UsuarioId` y `ExpiraEn`
- [X] T018 [P] Configurar `Moneda` y `Categoria` en `backend/GestionGastos.Api/Datos/Configuraciones/MonedaConfiguracion.cs` y `CategoriaConfiguracion.cs`: PK `CHAR(3)`, único de `NombreParaMostrar`, columna generada `PredeterminadaUnica` bajo índice único, y único `(UsuarioId, Tipo, Nombre)`
- [X] T019 [P] Configurar `Movimiento` en `backend/GestionGastos.Api/Datos/Configuraciones/MovimientoConfiguracion.cs`: `Monto` como `DECIMAL(17,4)`, `Fecha` como `DATE`, `Nota` como `VARCHAR(120)` e índices `(UsuarioId, Fecha DESC, Id DESC)` y `(UsuarioId, Fecha, MonedaCodigo, Tipo)`
- [X] T020 Sembrar el catálogo de monedas (ARS predeterminada, USD) y las 10 categorías predefinidas con `UsuarioId = NULL` en `backend/GestionGastos.Api/Datos/Seed/DatosIniciales.cs`, según las tablas de data-model.md
- [X] T021 Generar la migración inicial de EF Core en `backend/GestionGastos.Api/Datos/Migrations/` con `dotnet dotnet-ef migrations add Inicial`, y aplicarla a `gestiongastos` y a `gestiongastos_test`
- [X] T022 [P] Implementar los helpers de `ProblemDetails` RFC 9457 —incluido el `404` uniforme para recurso ajeno o inexistente— en `backend/GestionGastos.Api/Comun/Problemas.cs`
- [X] T023 [P] Implementar la resolución de "hoy" y de los límites del mes desde el header `X-Client-Timezone`, con fallback a UTC, en `backend/GestionGastos.Api/Comun/ZonaHorariaDelCliente.cs` (D-05)
- [X] T024 [P] Implementar los endpoints `/health` y `/health/db` en `backend/GestionGastos.Api/Features/Salud/SaludEndpoints.cs`
- [X] T025 Componer el arranque en `backend/GestionGastos.Api/Program.cs`: DI, `DbContext` con Pomelo leyendo `ConnectionStrings:MySql`, manejo de errores como `problem+json`, CORS para `http://localhost:5173` con credenciales, y `app.MapSaludEndpoints()`. Cada archivo de `Features/` expone un método de extensión `MapXEndpoints(this IEndpointRouteBuilder)` que su primera tarea registra acá
- [X] T026 [P] Crear el andamiaje de tests de integración —`WebApplicationFactory` contra el schema `gestiongastos_test`, migración al iniciar y limpieza transaccional entre tests— en `backend/GestionGastos.Api.Tests/Integracion/ApiFactory.cs` (D-11)
- [X] T027 [P] Crear el cliente HTTP con `credentials: 'include'`, el `QueryClientProvider` y el router base en `frontend/src/api/cliente.ts` y `frontend/src/App.tsx`
- [X] T028 [P] Crear el layout base y los tokens de color verificados contra contraste AA (4.5:1 texto normal, 3:1 texto grande y componentes) en `frontend/src/componentes/Layout.tsx` y `frontend/src/estilos/tokens.css`, con `lang="es"` en el documento — FR-048, FR-058

**Checkpoint**: dominio, esquema y aislamiento listos. `dotnet run` levanta y `/health/db` responde.

---

## Phase 3: User Story 1 - Cuenta propia y datos privados (Priority: P1) 🎯 MVP

**Goal**: una persona crea su cuenta, inicia y cierra sesión, y sus datos son inaccesibles
para cualquier otra cuenta. Cubre FR-001 a FR-005, FR-035 a FR-037, FR-040, FR-043, FR-047.

**Independent Test**: crear dos cuentas, cargar datos en cada una directamente por el
`DbContext` y verificar que ninguna sesión alcanza los datos de la otra, ni siquiera
apuntando al identificador ajeno; más el ciclo completo de alta, login, bloqueo por
intentos, expiración y logout.

### Tests for User Story 1 ⚠️

> Escribir estos tests **primero** y verificar que fallan antes de implementar.

- [X] T029 [P] [US1] Tests unitarios de normalización de email (minúsculas, `Trim`, colisión de unicidad) en `backend/GestionGastos.Api.Tests/Unitarios/NormalizacionDeEmailTests.cs` — FR-040, AC-02
- [X] T030 [P] [US1] Tests unitarios de la política de contraseña (7 rechaza, 8 acepta sin mayúsculas ni dígitos, 128 acepta, 129 rechaza) en `backend/GestionGastos.Api.Tests/Unitarios/PoliticaDeContrasenaTests.cs` — FR-037
- [X] T031 [P] [US1] Test de contrato de `POST /api/auth/registro` (201, 400 por email o contraseña inválidos, 409 por email repetido con otras mayúsculas) en `backend/GestionGastos.Api.Tests/Integracion/RegistroTests.cs` — AC-01, AC-02
- [X] T032 [P] [US1] Test de contrato de `POST /api/auth/login`, verificando que email inexistente y contraseña incorrecta devuelven **el mismo** cuerpo `401`, y que la cookie emitida viene `HttpOnly` y `SameSite=Strict`, en `backend/GestionGastos.Api.Tests/Integracion/LoginTests.cs` — AC-03, AC-04, FR-043, FR-055
- [X] T033 [P] [US1] Test de bloqueo tras 5 intentos fallidos, incluido el sexto con la contraseña correcta y la persistencia del bloqueo por 15 min, en `backend/GestionGastos.Api.Tests/Integracion/BloqueoPorIntentosTests.cs` — AC-54, FR-047
- [X] T135 [P] [US1] Test de dos sesiones simultáneas de la misma cuenta: cerrar una deja la otra operativa, en `backend/GestionGastos.Api.Tests/Integracion/SesionesSimultaneasTests.cs` — FR-066
- [X] T034 [P] [US1] Test de que `POST /api/auth/logout` invalida la sesión en el servidor y que reusar la cookie anterior devuelve 401, en `backend/GestionGastos.Api.Tests/Integracion/LogoutTests.cs` — AC-09, FR-005
- [X] T035 [P] [US1] Test de expiración por inactividad: adelantar `ExpiraEn` más de 24 h y verificar que se exige autenticarse de nuevo, en `backend/GestionGastos.Api.Tests/Integracion/ExpiracionDeSesionTests.cs` — AC-36, SC-010
- [X] T036 [P] [US1] **Test de aislamiento (Principio I)**: sembrar movimientos y categorías propias de dos usuarios y verificar que el global query filter no devuelve los ajenos ni permite modificarlos, en `backend/GestionGastos.Api.Tests/Aislamiento/FiltroGlobalTests.cs` — AC-06, AC-07, FR-004, SC-005
- [X] T037 [P] [US1] Test de que una ruta protegida sin cookie válida devuelve 401 y no ejecuta la acción, en `backend/GestionGastos.Api.Tests/Integracion/RutaProtegidaTests.cs` — AC-05
- [X] T129 [P] [US1] Test de que un `POST`, `PUT` o `DELETE` con `Origin` de otro sitio se rechaza con 403 y no modifica ningún dato, aun con cookie de sesión válida, en `backend/GestionGastos.Api.Tests/Integracion/OrigenDeLaPeticionTests.cs` — FR-056
- [X] T038 [P] [US1] Test de que el hash almacenado no contiene la contraseña en texto plano y responde al formato Argon2id, en `backend/GestionGastos.Api.Tests/Integracion/HashDeContrasenaTests.cs` — AC-35, SC-006

### Implementation for User Story 1

- [X] T039 [P] [US1] Implementar `HasheadorContrasena` con Argon2id (salt de 16 bytes, hash de 32, `m=19MiB t=2 p=1`, parámetros embebidos en el registro) en `backend/GestionGastos.Api/Seguridad/HasheadorContrasena.cs` — FR-035, D-02
- [X] T040 [P] [US1] Implementar `AlmacenDeSesiones` como `ITicketStore` sobre la tabla `Sesiones` (crear, renovar, recuperar, eliminar), admitiendo varias sesiones simultáneas por usuario, en `backend/GestionGastos.Api/Seguridad/AlmacenDeSesiones.cs` — FR-005, FR-036, FR-066, D-01
- [X] T041 [P] [US1] Implementar `ControlDeIntentos` (incrementar, bloquear a los 5 por 15 min, resetear en login exitoso) en `backend/GestionGastos.Api/Seguridad/ControlDeIntentos.cs` — FR-047, D-03
- [X] T042 [US1] Registrar la autenticación por cookie en `backend/GestionGastos.Api/Program.cs`: cookie `gg_sesion` `HttpOnly`/`SameSite=Strict`/`Secure` fuera de desarrollo local, `ExpireTimeSpan` de 24 h, `SlidingExpiration = true` y el `ITicketStore` de T040 — FR-036, FR-055
- [X] T128 [US1] Implementar el rechazo de peticiones que no provienen de la propia aplicación —validación de `Origin`/`Sec-Fetch-Site` en `POST`, `PUT` y `DELETE`, con `403` antes de tocar dato alguno— en `backend/GestionGastos.Api/Seguridad/OrigenDeLaPeticion.cs`, registrado como middleware en `Program.cs` — FR-056
- [X] T043 [US1] Configurar la política de autorización por defecto (`RequireAuthenticatedUser`) y eximir explícitamente registro, login y salud, en `backend/GestionGastos.Api/Program.cs` — FR-003
- [X] T044 [US1] Implementar `POST /api/auth/registro` con normalización de email, validación de longitud de contraseña y 409 ante email existente, en `backend/GestionGastos.Api/Features/Auth/AuthEndpoints.cs`, exponiendo `MapAuthEndpoints()` y registrándolo en `Program.cs` — FR-001, FR-037, FR-040
- [X] T045 [US1] Implementar `POST /api/auth/login` con verificación contra hash señuelo cuando el email no existe, para no delatar su existencia por tiempo de respuesta, en `backend/GestionGastos.Api/Features/Auth/AuthEndpoints.cs` — FR-002, FR-043, D-03
- [X] T046 [US1] Implementar `POST /api/auth/logout` eliminando la fila de sesión, y `GET /api/auth/me`, en `backend/GestionGastos.Api/Features/Auth/AuthEndpoints.cs` — FR-005
- [X] T047 [P] [US1] Implementar la pantalla de login en `frontend/src/paginas/Login.tsx`, mostrando el motivo único de rechazo
- [X] T048 [P] [US1] Implementar la pantalla de registro en `frontend/src/paginas/Registro.tsx`, con la regla de 8 a 128 caracteres visible
- [X] T049 [US1] Implementar rutas protegidas, la pantalla principal como destino tras autenticar, la navegación a listado, dashboard, categorías, alta y cierre de sesión, y la redirección a login ante cualquier 401 conservando los datos ya tipeados del formulario en curso, en `frontend/src/App.tsx` y `frontend/src/api/cliente.ts` — AC-05, AC-36, FR-053, FR-060
- [X] T050 [US1] Agregar la acción de cerrar sesión al layout en `frontend/src/componentes/Layout.tsx` — AC-09
- [X] T051 [P] [US1] Tests Vitest de login y registro (mensajes de error, aterrizaje en la pantalla principal tras autenticar, y conservación de los datos tipeados cuando un 401 interrumpe el envío de un formulario) en `frontend/src/tests/Autenticacion.test.tsx` — FR-053, FR-060

**Checkpoint**: US1 completa. Hay cuentas aisladas, sesión con expiración y logout que invalida del lado del servidor.

---

## Phase 4: User Story 2 - Registrar un gasto o un ingreso en segundos (Priority: P2)

**Goal**: registrar un movimiento con monto y categoría, tomando fecha y moneda por
defecto. Cubre FR-006, FR-010 a FR-019, FR-022, FR-044, FR-045.

**Independent Test**: cargar un gasto y un ingreso con los valores mínimos y verificar que
quedan con la fecha de hoy y la moneda predeterminada; y que monto inválido, moneda fuera
del catálogo, falta de categoría, nota larga y fecha futura se rechazan sin crear nada.

### Tests for User Story 2 ⚠️

- [X] T052 [P] [US2] Test de contrato de `GET /api/monedas` (devuelve el catálogo con exactamente una predeterminada) en `backend/GestionGastos.Api.Tests/Integracion/MonedasTests.cs` — AC-48
- [X] T053 [P] [US2] Test de contrato de `GET /api/categorias` (predefinidas visibles, filtro por tipo, solo activas por defecto, ninguna de otro usuario) en `backend/GestionGastos.Api.Tests/Integracion/CategoriasConsultaTests.cs` — AC-10, FR-010
- [X] T054 [P] [US2] Tests unitarios de validación de monto contra los decimales de la moneda: `0`, negativo, `10.999` en moneda de 2 decimales, 13 dígitos enteros aceptados y 14 rechazados, en `backend/GestionGastos.Api.Tests/Unitarios/ValidacionDeMontoTests.cs` — AC-18, FR-017
- [X] T055 [P] [US2] **Test de dos monedas (Principio V)** en `POST /api/movimientos`: registrar el mismo monto en cada moneda y verificar que cada uno conserva la suya, para un gasto y para un ingreso, en `backend/GestionGastos.Api.Tests/Integracion/MovimientoCrearTests.cs` — AC-15, AC-16, AC-37
- [X] T056 [P] [US2] Test de valores por defecto: sin `fecha` toma hoy en la zona del header `X-Client-Timezone`, sin `monedaCodigo` toma la predeterminada, en `backend/GestionGastos.Api.Tests/Integracion/MovimientoDefaultsTests.cs` — AC-17, AC-38, FR-039
- [X] T057 [P] [US2] Test de la matriz de rechazos (monto inválido, sin categoría, moneda inexistente, categoría de tipo cruzado, nota de 121 caracteres, fecha futura), verificando en cada caso que no se creó nada, en `backend/GestionGastos.Api.Tests/Integracion/MovimientoValidacionTests.cs` — AC-18, AC-39, AC-40, AC-52, FR-022, FR-045
- [X] T058 [P] [US2] **Test de aislamiento (Principio I)**: enviar `usuarioId` de otro usuario en el cuerpo y verificar que el movimiento queda en la sesión activa y el listado del otro no cambia, en `backend/GestionGastos.Api.Tests/Aislamiento/PropietarioIgnoradoTests.cs` — AC-08, FR-004, SC-005
- [X] T059 [P] [US2] Test de que insertar una moneda nueva en la tabla `Monedas` la vuelve utilizable sin recompilar, en `backend/GestionGastos.Api.Tests/Integracion/MonedaNuevaSinCodigoTests.cs` — AC-49, SC-008
- [X] T060 [P] [US2] Test de que la nota de solo espacios se persiste como `null` y la de 120 caracteres se acepta, en `backend/GestionGastos.Api.Tests/Integracion/NotaDeMovimientoTests.cs` — AC-50, AC-51, AC-52

### Implementation for User Story 2

- [X] T061 [P] [US2] Implementar `ValidacionDeMonto`, que lee `Moneda.Decimales` de la fila y verifica > 0, escala y 13 dígitos enteros, en `backend/GestionGastos.Api/Comun/ValidacionDeMonto.cs` — FR-017, D-06
- [X] T062 [US2] Implementar `GET /api/monedas` en `backend/GestionGastos.Api/Features/Monedas/MonedasEndpoints.cs`, exponiendo `MapMonedasEndpoints()` y registrándolo en `Program.cs` — FR-011, FR-012
- [X] T063 [US2] Implementar `GET /api/categorias` con el parámetro `tipo`, devolviendo predefinidas más propias activas, en `backend/GestionGastos.Api/Features/Categorias/CategoriasEndpoints.cs`, exponiendo `MapCategoriasEndpoints()` y registrándolo en `Program.cs` — FR-006, FR-010
- [X] T064 [US2] Implementar `POST /api/movimientos` con defaults de fecha y moneda, validación completa y asignación del propietario desde la sesión, en `backend/GestionGastos.Api/Features/Movimientos/MovimientosEndpoints.cs`, exponiendo `MapMovimientosEndpoints()` y registrándolo en `Program.cs` — FR-013 a FR-019, FR-044, FR-045
- [X] T065 [US2] Enviar el header `X-Client-Timezone` con `Intl.DateTimeFormat().resolvedOptions().timeZone` en cada request desde `frontend/src/api/cliente.ts` — FR-039, D-05
- [X] T066 [P] [US2] Implementar el selector de moneda alimentado por `GET /api/monedas`, sin ninguna lista local de monedas, en `frontend/src/componentes/SelectorMoneda.tsx` — FR-026, SC-008
- [X] T067 [P] [US2] Implementar el selector de categoría filtrado por el tipo en curso en `frontend/src/componentes/SelectorCategoria.tsx` — AC-10, FR-044
- [X] T068 [US2] Implementar el formulario de alta en `frontend/src/paginas/MovimientoFormulario.tsx`: tipo con "gasto" por defecto, fecha con control nativo, moneda con la predeterminada, nota opcional, confirmación visible tras guardar y reinicio de monto y nota conservando el resto — FR-044, FR-052, FR-063, SC-004
- [X] T069 [US2] Asegurar la accesibilidad del formulario en `frontend/src/paginas/MovimientoFormulario.tsx`: etiqueta asociada por control, foco visible y recorrido completo por teclado hasta el envío — AC-55, FR-048
- [X] T070 [P] [US2] Tests Vitest del formulario (valores por defecto, mensajes de rechazo por campo cuando varios son inválidos a la vez, cambio de tipo que repuebla el selector de categoría, confirmación visible con reinicio de monto y nota tras guardar, y campo de monto que muestra miles al tipear y emite decimal con punto) en `frontend/src/tests/MovimientoFormulario.test.tsx` — FR-052, FR-062

**Checkpoint**: US1 + US2 funcionan. Ya se pueden cargar movimientos, aunque todavía no consultarlos.

---

## Phase 5: User Story 3 - Consultar y corregir el historial (Priority: P3)

**Goal**: listado filtrable y paginado, con edición y borrado. Cubre FR-020, FR-021,
FR-023 a FR-027, FR-038, FR-041, FR-046.

**Independent Test**: cargar movimientos en distintas fechas, categorías y monedas y
verificar que cada filtro devuelve exactamente el subconjunto esperado, que la paginación
no repite ni omite entre movimientos de la misma fecha, y que editar o eliminar cambia el
listado en consecuencia.

### Tests for User Story 3 ⚠️

- [X] T071 [P] [US3] Test de que el listado sin filtros devuelve solo el mes actual del usuario, resuelto por `X-Client-Timezone`, en `backend/GestionGastos.Api.Tests/Integracion/ListadoPorDefectoTests.cs` — AC-25, FR-039
- [X] T072 [P] [US3] Tests de filtros de rango de fechas inclusivo, rango de un solo día, categoría y moneda, más el rechazo del rango invertido, en `backend/GestionGastos.Api.Tests/Integracion/ListadoFiltrosTests.cs` — AC-23, AC-24, AC-26, AC-45
- [X] T073 [P] [US3] Test de paginación con 120 movimientos, varios en la misma fecha: 50 por página, `total` correcto y recorrido de las 3 páginas sin repetidos ni faltantes, en `backend/GestionGastos.Api.Tests/Integracion/PaginacionTests.cs` — FR-038, FR-041
- [X] T074 [P] [US3] **Test de aislamiento (Principio I)** de `GET`, `PUT` y `DELETE` sobre el identificador de un movimiento ajeno: 404 idéntico al de un id inexistente y recurso ajeno sin cambios, en `backend/GestionGastos.Api.Tests/Aislamiento/MovimientoAjenoTests.cs` — AC-07, FR-004, SC-005
- [X] T075 [P] [US3] Tests de edición: cambiar monto, cambiar categoría y fecha, editar y borrar la nota, y verificar que el tipo no es modificable, en `backend/GestionGastos.Api.Tests/Integracion/MovimientoEditarTests.cs` — AC-19, AC-20, AC-53, FR-044
- [X] T076 [P] [US3] Test de eliminación de un movimiento propio en `backend/GestionGastos.Api.Tests/Integracion/MovimientoEliminarTests.cs` — AC-21, FR-021
- [X] T127 [P] [US3] Test de edición de un movimiento con categoría dada de baja: cambiar solo el monto se acepta y conserva la categoría; asignar otra categoría inactiva se rechaza, en `backend/GestionGastos.Api.Tests/Integracion/MovimientoCategoriaInactivaTests.cs` — FR-049

### Implementation for User Story 3

- [X] T077 [US3] Implementar la consulta del listado —filtros aplicados antes de paginar, orden `Fecha DESC, Id DESC`, `COUNT` del total— y el DTO `PaginaDeMovimientos` en `backend/GestionGastos.Api/Features/Movimientos/ConsultaDeMovimientos.cs` — FR-038, FR-041, D-07
- [X] T078 [US3] Implementar `GET /api/movimientos` y `GET /api/movimientos/{id}` en `backend/GestionGastos.Api/Features/Movimientos/MovimientosEndpoints.cs` — FR-023 a FR-027
- [X] T079 [US3] Implementar `PUT /api/movimientos/{id}` (monto, moneda, categoría, fecha y nota; el tipo no), exigiendo `Activa = true` solo cuando la categoría **cambia**, en `backend/GestionGastos.Api/Features/Movimientos/MovimientosEndpoints.cs` — FR-020, FR-044, FR-049
- [X] T080 [US3] Implementar `DELETE /api/movimientos/{id}` en `backend/GestionGastos.Api/Features/Movimientos/MovimientosEndpoints.cs` — FR-021
- [X] T081 [P] [US3] Implementar los hooks de TanStack Query de movimientos, con invalidación tras alta, edición y borrado, en `frontend/src/api/movimientos.ts` — AC-19, AC-21
- [X] T133 [P] [US2] Implementar el campo de monto con enmascarado en `frontend/src/componentes/CampoDeMonto.tsx`: `type="text"` con `inputmode="decimal"`, coma decimal, separador de miles visible al tipear, tecla `.` del pad mapeada a coma, y valor emitido como decimal con punto — FR-062
- [X] T126 [P] [US3] Implementar el formateador de montos que toma decimales y nombre de la moneda del catálogo, sin ninguna constante de formato, en `frontend/src/comun/formatoDeMonto.ts` — FR-051, SC-008
- [X] T132 [P] [US3] Tests Vitest del formateador de montos con dos monedas de distinta cantidad de decimales, verificando que una moneda de 0 decimales no muestra centavos y que agregar una moneda al catálogo no requiere tocar el formateador, en `frontend/src/tests/formatoDeMonto.test.ts` — FR-051, SC-008
- [X] T082 [US3] Implementar el listado con columnas de monto, moneda, categoría, fecha y nota —mostrada como texto plano y truncada con acceso al contenido completo—, usando el formateador de T126, en `frontend/src/paginas/Movimientos.tsx` — AC-22, AC-44, AC-50, FR-051, FR-061
- [X] T083 [US3] Implementar los filtros de fecha, categoría y moneda, con reseteo a la página 1 ante cualquier cambio de filtro y una acción explícita para volver a los valores por defecto, en `frontend/src/paginas/Movimientos.tsx` — FR-038, FR-064
- [X] T084 [US3] Implementar la navegación entre páginas conservando los filtros vigentes y mostrando el total de coincidencias, en `frontend/src/componentes/Paginacion.tsx` — FR-038
- [ ] T085 [US3] Habilitar la edición reutilizando el formulario de alta en `frontend/src/paginas/MovimientoFormulario.tsx`, mostrando la categoría vigente aunque esté dada de baja e indicándola como tal, sin ofrecerla para otros movimientos — FR-020, FR-049
- [X] T086 [US3] Implementar el diálogo de confirmación explícita de eliminación, indicando qué se elimina, en `frontend/src/componentes/ConfirmarEliminacion.tsx` — AC-21, FR-046
- [X] T087 [P] [US3] Tests Vitest de listado, filtros, reseteo de página, confirmación de borrado y renderizado de una nota con contenido tipo marcado, que debe verse como texto, en `frontend/src/tests/Movimientos.test.tsx` — FR-061

**Checkpoint**: el ciclo completo de carga, consulta y corrección funciona.

---

## Phase 6: User Story 4 - Entender en qué se va la plata (Priority: P4)

**Goal**: dashboard con gastos por categoría y balance por moneda, y resumen del mes en la
pantalla principal. Cubre FR-028 a FR-034, FR-042.

**Independent Test**: cargar gastos e ingresos conocidos en dos monedas y verificar que
cada total, subtotal y balance es exactamente la suma esperada de su moneda, y que los
filtros de fecha y moneda recortan esos números de forma consistente.

### Tests for User Story 4 ⚠️

- [ ] T088 [P] [US4] **Test de dos monedas (Principio V)**: gastos de dos monedas en una misma categoría producen un total por moneda y ninguno mezclado, en `backend/GestionGastos.Api.Tests/Integracion/DashboardPorCategoriaTests.cs` — AC-27, AC-41, SC-007
- [ ] T089 [P] [US4] Test de balance por moneda igual a ingresos menos gastos de esa moneda, sin ningún total consolidado, en `backend/GestionGastos.Api.Tests/Integracion/DashboardBalanceTests.cs` — AC-28, AC-42, FR-033
- [ ] T090 [P] [US4] Test de los filtros de rango de fechas y de moneda del dashboard, inclusivos en ambos extremos, en `backend/GestionGastos.Api.Tests/Integracion/DashboardFiltrosTests.cs` — AC-29, AC-46
- [ ] T091 [P] [US4] Test de período sin movimientos: ceros para todas las monedas del catálogo y ninguna respuesta de error, en `backend/GestionGastos.Api.Tests/Integracion/DashboardSinDatosTests.cs` — AC-31, FR-034, FR-042
- [ ] T092 [P] [US4] Test de que `GET /api/resumen` coincide con `GET /api/dashboard` filtrado por el mes actual del usuario, en `backend/GestionGastos.Api.Tests/Integracion/ResumenDelMesTests.cs` — AC-30, AC-43
- [ ] T093 [P] [US4] Test de que editar el monto, cambiar la categoría, cambiar la moneda y eliminar un movimiento se reflejan en los totales, incluido el traspaso entre monedas, en `backend/GestionGastos.Api.Tests/Integracion/DashboardRecalculoTests.cs` — AC-19, AC-20, AC-21, AC-47
- [ ] T094 [P] [US4] **Test de aislamiento (Principio I)**: los totales de un usuario no incluyen ningún movimiento de otro, en `backend/GestionGastos.Api.Tests/Aislamiento/DashboardAjenoTests.cs` — AC-06, FR-004, SC-005

### Implementation for User Story 4

- [ ] T095 [US4] Implementar la agregación de gastos por `(CategoriaId, MonedaCodigo)` traducida a `GROUP BY` en SQL, con un tipo de acumulación que admita totales por encima del límite de un movimiento individual y devolviendo el nombre incluso de categorías dadas de baja, en `backend/GestionGastos.Api/Features/Dashboard/ConsultaDeTotales.cs` — FR-028, FR-057, AC-14, Principio V
- [ ] T096 [US4] Implementar la agregación de balance por `(MonedaCodigo, Tipo)` y la regla de FR-042 sobre qué monedas se devuelven, en `backend/GestionGastos.Api/Features/Dashboard/ConsultaDeTotales.cs` — FR-029, FR-042
- [ ] T097 [US4] Implementar `GET /api/dashboard` con los filtros de fecha y moneda en `backend/GestionGastos.Api/Features/Dashboard/DashboardEndpoints.cs`, exponiendo `MapDashboardEndpoints()` y registrándolo en `Program.cs` — FR-030, FR-031
- [ ] T098 [US4] Implementar `GET /api/resumen` con el mes actual resuelto en la zona local del usuario en `backend/GestionGastos.Api/Features/Dashboard/DashboardEndpoints.cs` — FR-032, FR-039
- [ ] T099 [P] [US4] Implementar los hooks de TanStack Query de dashboard y resumen en `frontend/src/api/dashboard.ts`
- [ ] T100 [US4] Implementar el dashboard con el gráfico de gastos por categoría (Recharts), con nombre y total legibles por elemento, la misma información accesible en texto y el estado explícito "sin datos", con categorías ordenadas por total descendente y monedas en orden estable, usando el formateador de T126, en `frontend/src/paginas/Dashboard.tsx` — AC-27, AC-31, FR-050, FR-051, FR-059
- [ ] T101 [US4] Implementar los filtros de rango de fechas y de moneda del dashboard, independientes de los del listado, en `frontend/src/paginas/Dashboard.tsx` — AC-29, AC-46
- [ ] T102 [US4] Implementar la pantalla principal con el total ingresado y el gastado del mes, discriminados por moneda, con el balance negativo distinguible por algo más que el color, usando el formateador de T126, en `frontend/src/paginas/Inicio.tsx` — AC-30, AC-43, FR-051, FR-059
- [ ] T103 [P] [US4] Tests Vitest del dashboard: estado sin datos distinguible de una falla de comunicación y del estado de espera, un bloque de totales por moneda, ningún total consolidado, categorías ordenadas por total descendente, balance negativo con su signo, y cada categoría del gráfico localizable por su nombre y su total en texto, en `frontend/src/tests/Dashboard.test.tsx` — SC-009, FR-050, FR-054, FR-059

**Checkpoint**: la aplicación responde las dos preguntas del usuario. Alcance funcional casi completo.

---

## Phase 7: User Story 5 - Personalizar la categorización (Priority: P5)

**Goal**: crear, renombrar y dar de baja categorías propias sin perder historial. Cubre
FR-007, FR-008, FR-009, FR-046.

**Independent Test**: crear una categoría propia, usarla en un movimiento, renombrarla y
darla de baja, verificando en cada paso el formulario, el listado y el dashboard.

### Tests for User Story 5 ⚠️

- [ ] T104 [P] [US5] Test de creación de categoría propia y de su visibilidad solo para su dueño en `backend/GestionGastos.Api.Tests/Integracion/CategoriaCrearTests.cs` — AC-12
- [ ] T105 [P] [US5] Test de que renombrar se refleja en los movimientos ya registrados, en el listado y en el dashboard, en `backend/GestionGastos.Api.Tests/Integracion/CategoriaRenombrarTests.cs` — AC-13
- [ ] T106 [P] [US5] Test de baja lógica: deja de ofrecerse, pero los movimientos conservan su nombre y siguen sumando en el total por categoría, en `backend/GestionGastos.Api.Tests/Integracion/CategoriaBajaTests.cs` — AC-14, FR-009
- [ ] T107 [P] [US5] Test de que `PUT` y `DELETE` sobre una categoría predefinida se rechazan y la dejan sin cambios, en `backend/GestionGastos.Api.Tests/Integracion/CategoriaDelSistemaTests.cs` — AC-11, FR-006
- [ ] T108 [P] [US5] **Test de aislamiento (Principio I)** de `PUT` y `DELETE` sobre una categoría de otro usuario: 404 y categoría ajena intacta, en `backend/GestionGastos.Api.Tests/Aislamiento/CategoriaAjenaTests.cs` — FR-004, US1 escenario 8, SC-005
- [ ] T109 [P] [US5] Test de nombre duplicado: rechazado dentro del mismo usuario y tipo, permitido entre usuarios distintos, en `backend/GestionGastos.Api.Tests/Integracion/CategoriaNombreDuplicadoTests.cs`

### Implementation for User Story 5

- [ ] T110 [US5] Implementar `POST /api/categorias` con validación de nombre y unicidad por `(UsuarioId, Tipo, Nombre)` en `backend/GestionGastos.Api/Features/Categorias/CategoriasEndpoints.cs` — FR-007
- [ ] T111 [US5] Implementar `PUT /api/categorias/{id}`, rechazando las del sistema con 403 y las ajenas con 404, en `backend/GestionGastos.Api/Features/Categorias/CategoriasEndpoints.cs` — FR-008, AC-11
- [ ] T112 [US5] Implementar `DELETE /api/categorias/{id}` como baja lógica (`Activa = false`, sin borrar la fila) en `backend/GestionGastos.Api/Features/Categorias/CategoriasEndpoints.cs` — FR-009, AC-14
- [ ] T113 [P] [US5] Implementar la pantalla de gestión de categorías, listando solo las activas y distinguiendo las predefinidas como no editables, en `frontend/src/paginas/Categorias.tsx` — AC-11, AC-12
- [ ] T114 [US5] Reutilizar el diálogo de confirmación explícita para la baja de categoría en `frontend/src/paginas/Categorias.tsx` — FR-046
- [ ] T115 [P] [US5] Tests Vitest de la pantalla de categorías (crear, renombrar, baja con confirmación, predefinidas bloqueadas) en `frontend/src/tests/Categorias.test.tsx`

**Checkpoint**: las cinco historias funcionan de forma independiente.

---

## Phase 8: Polish & Cross-Cutting Concerns

**Purpose**: rendimiento, accesibilidad y cierre de las puertas de calidad de la constitución.

- [ ] T116 [P] Implementar el sembrador de datos de rendimiento (1000 y 10 000 movimientos en dos monedas) en `backend/GestionGastos.Api.Tests/Rendimiento/SembradorDeDatos.cs`
- [ ] T117 Medir el p95 del dashboard sobre 100 ejecuciones con 1000 y con 10 000 movimientos en `backend/GestionGastos.Api.Tests/Rendimiento/DashboardRendimientoTests.cs` — SC-001, SC-002
- [ ] T118 Medir el p95 del guardado de un movimiento sobre 100 ejecuciones en `backend/GestionGastos.Api.Tests/Rendimiento/GuardadoRendimientoTests.cs` — SC-003
- [ ] T119 [P] Verificar con `EXPLAIN` que el listado y las agregaciones usan los índices de T019, y registrar el resultado en `specs/001-gestion-gastos/research.md` (sección D-07/D-08)
- [ ] T120 [P] Implementar la purga de sesiones vencidas apoyada en el índice de `ExpiraEn` en `backend/GestionGastos.Api/Seguridad/AlmacenDeSesiones.cs` — FR-036
- [ ] T130 [P] Implementar los indicadores de espera del listado y del dashboard, y el tratamiento de fallas de comunicación con opción de reintentar, distinguibles de un período sin resultados, en `frontend/src/componentes/EstadoDeCarga.tsx` y los hooks de `frontend/src/api/` — FR-054
- [ ] T131 [P] Test de agregación en el extremo superior: 10 000 movimientos de monto máximo en una misma categoría y moneda, verificando que el total no desborda ni pierde precisión, en `backend/GestionGastos.Api.Tests/Rendimiento/AgregacionExtremaTests.cs` — FR-057
- [ ] T134 [P] Verificar en ancho de teléfono (360 px) que el formulario de carga se completa sin desplazamiento horizontal y que el listado sigue siendo consultable, ajustando `frontend/src/estilos/tokens.css` y las páginas involucradas — FR-065
- [ ] T121 [P] Auditar el contraste AA de texto y componentes en `frontend/src/estilos/tokens.css` y corregir lo que no llegue a 4.5:1 / 3:1, y verificar que el documento declara `lang="es"` y que todo mensaje visible está en español — FR-048, FR-058
- [ ] T122 [P] Recorrer con teclado el listado, el dashboard y la gestión de categorías verificando foco visible y etiquetas, ajustando `frontend/src/componentes/Layout.tsx` — FR-048
- [ ] T123 [P] Actualizar `AGENTS.md` con los comandos reales de migración y de tests, y con el schema `gestiongastos_test`
- [ ] T124 Verificar que `dotnet test` y `pnpm test` pasan en verde desde `backend/GestionGastos.Api/` y `frontend/` respectivamente — puerta "verde antes de mergear"
- [ ] T125 Ejecutar de punta a punta los escenarios V-01 a V-06 de `specs/001-gestion-gastos/quickstart.md` y anotar las desviaciones

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Fase 1)**: sin dependencias.
- **Foundational (Fase 2)**: depende de la Fase 1. **Bloquea todas las historias.**
- **US1 (Fase 3)**: depende de la Fase 2. Ninguna otra historia puede probarse de verdad
  sin ella, porque todas exigen sesión autenticada (FR-003).
- **US2 (Fase 4)**: depende de la Fase 2; en la práctica también de US1, porque sus
  endpoints requieren sesión.
- **US3 (Fase 5)**: depende de US2 — necesita movimientos que listar y corregir.
- **US4 (Fase 6)**: depende de US2 — necesita movimientos que totalizar. No depende de US3.
- **US5 (Fase 7)**: depende de US2 para el selector de categorías; independiente de US3 y US4.
- **Polish (Fase 8)**: depende de las historias que se quieran cubrir.

### User Story Dependencies

```text
Setup → Foundational → US1 (P1) → US2 (P2) ─┬→ US3 (P3)
                                            ├→ US4 (P4)
                                            └→ US5 (P5)
```

US3, US4 y US5 no dependen entre sí: una vez cerrada US2 pueden encararse en cualquier
orden o en paralelo.

> **Nota sobre independencia**: la plantilla asume historias que arrancan todas tras la
> fase Foundational. Acá no es el caso y conviene decirlo explícitamente: US2 a US5
> requieren la sesión de US1, porque FR-003 exige autenticación para toda pantalla y toda
> acción. Cada historia sigue siendo *verificable* por separado, pero no *implementable*
> antes de US1.

### Within Each User Story

- Los tests se escriben primero y deben fallar antes de implementar.
- Entidades → consultas/servicios → endpoints → frontend.
- La historia se cierra antes de pasar a la siguiente prioridad.

### Parallel Opportunities

- **Fase 1**: T005, T006, T007 y T008 en paralelo tras T001–T004.
- **Fase 2**: las seis entidades T009–T014 en paralelo; después T017, T018 y T019 en
  paralelo; T022, T023, T024, T026, T027 y T028 en paralelo entre sí.
- **Fase 3 (US1)**: los once tests T029–T038 y T129 en paralelo; luego T039, T040 y T041 en
  paralelo; T047 y T048 en paralelo. T042, T128 y T043 tocan `Program.cs`, así que van en
  serie y en ese orden.
- **Fase 4 (US2)**: los nueve tests T052–T060 en paralelo; T066 y T067 en paralelo. T062,
  T063 y T064 registran su grupo de endpoints en `Program.cs`, así que van en serie entre sí
  y detrás de T061.
- **Fase 5 (US3)**: los siete tests T071–T076 y T127 en paralelo; T081, T126 y T132 en
  paralelo. Los endpoints T078, T079 y T080 tocan el mismo archivo, así que van en serie.
- **Fase 6 (US4)**: los siete tests T088–T094 en paralelo.
- **Fase 7 (US5)**: los seis tests T104–T109 en paralelo.
- **Fase 8**: T116, T119, T120, T121, T122, T123, T130 y T131 en paralelo.

---

## Parallel Example: User Story 1

```bash
# Los diez tests de US1 juntos (todos deben fallar antes de implementar):
Task: "Tests unitarios de normalización de email en backend/GestionGastos.Api.Tests/Unitarios/NormalizacionDeEmailTests.cs"
Task: "Tests unitarios de la política de contraseña en backend/GestionGastos.Api.Tests/Unitarios/PoliticaDeContrasenaTests.cs"
Task: "Test de contrato de registro en backend/GestionGastos.Api.Tests/Integracion/RegistroTests.cs"
Task: "Test de contrato de login en backend/GestionGastos.Api.Tests/Integracion/LoginTests.cs"
Task: "Test de bloqueo por intentos en backend/GestionGastos.Api.Tests/Integracion/BloqueoPorIntentosTests.cs"
Task: "Test de logout en backend/GestionGastos.Api.Tests/Integracion/LogoutTests.cs"
Task: "Test de expiración de sesión en backend/GestionGastos.Api.Tests/Integracion/ExpiracionDeSesionTests.cs"
Task: "Test de aislamiento del filtro global en backend/GestionGastos.Api.Tests/Aislamiento/FiltroGlobalTests.cs"
Task: "Test de ruta protegida en backend/GestionGastos.Api.Tests/Integracion/RutaProtegidaTests.cs"
Task: "Test del hash de contraseña en backend/GestionGastos.Api.Tests/Integracion/HashDeContrasenaTests.cs"

# Los tres componentes de seguridad juntos (archivos distintos):
Task: "Implementar HasheadorContrasena en backend/GestionGastos.Api/Seguridad/HasheadorContrasena.cs"
Task: "Implementar AlmacenDeSesiones en backend/GestionGastos.Api/Seguridad/AlmacenDeSesiones.cs"
Task: "Implementar ControlDeIntentos en backend/GestionGastos.Api/Seguridad/ControlDeIntentos.cs"
```

---

## Implementation Strategy

### MVP First (User Story 1)

1. Fase 1: Setup.
2. Fase 2: Foundational (bloquea todo lo demás).
3. Fase 3: US1.
4. **PARAR Y VALIDAR**: correr V-01 de `quickstart.md`, incluidos los cuatro pasos de
   aislamiento entre dos cuentas.
5. Con eso ya hay una cuenta personal privada, que es el valor que la propia spec le
   atribuye a US1.

> **Sobre el MVP**: US1 sola satisface el Principio I pero no el II — todavía no se puede
> registrar nada. El primer incremento demostrable a un usuario es **US1 + US2**. Vale la
> pena cerrar US1 como checkpoint técnico, pero conviene no llamarlo "producto" hasta US2.

### Incremental Delivery

1. Setup + Foundational → base lista.
2. + US1 → cuentas aisladas, sesión, logout. Checkpoint técnico.
3. + US2 → se puede registrar. **Primer incremento demostrable.**
4. + US3 → se puede consultar y corregir. Aplicación usable de punta a punta.
5. + US4 → responde "en qué se me va la plata". Alcance del PRD casi completo.
6. + US5 → categorización propia. Alcance completo.
7. + Polish → cierra SC-001 a SC-003 y FR-048.

### Parallel Team Strategy

1. El equipo hace Setup + Foundational junto.
2. US1 la toma una sola persona: es el cimiento del que dependen las demás y el principio
   no negociable.
3. Cerrada US1, una persona toma US2. No conviene paralelizar acá: US3, US4 y US5 consumen
   el modelo de movimiento que US2 define.
4. Cerrada US2, en paralelo: A → US3, B → US4, C → US5.
5. Polish al final, con las tareas de rendimiento y accesibilidad repartidas.

---

## Notes

- Las tareas marcadas [P] tocan archivos distintos y no dependen de tareas pendientes.
- Los endpoints de un mismo archivo (`MovimientosEndpoints.cs`, `CategoriasEndpoints.cs`,
  `AuthEndpoints.cs`, `DashboardEndpoints.cs`) **no** llevan [P] entre sí, aunque
  pertenezcan a historias distintas. Tampoco lo llevan las tareas que registran su grupo de
  endpoints en `Program.cs` (T044, T062, T063, T064, T097).
- **T126 a T132 rompen el orden numérico a propósito**: se agregaron después del análisis de
  consistencia y están ubicadas en su lugar lógico —T128 y T129 en la fase 3, T126 y T127 en
  la fase 5 junto con T132, T130 y T131 en la fase 8—, no al final. El número es un identificador estable,
  no el orden de ejecución; el orden lo fija la sección de dependencias.
- Cada test de aislamiento (T036, T058, T074, T094, T108) y cada test de dos monedas (T055,
  T088) es obligatorio por constitución: no se pueden saltear para acelerar una fase.
- Verificar que los tests fallan antes de implementar.
- Commitear por tarea o por grupo lógico.
- Cualquier funcionalidad que no trace a un FR de `spec.md` no va: el alcance del PRD es
  vinculante (Principio III).

# Fase 0 — Investigación: Gestión de Gastos Personales

**Feature**: `001-gestion-gastos` | **Fecha**: 2026-08-15 | **Plan**: [plan.md](./plan.md)

El stack está fijado por la constitución (sección "Restricciones Técnicas y de Seguridad")
y por `AGENTS.md`, así que no se investigan lenguajes ni frameworks base. Lo que sigue
resuelve las decisiones que la spec deja abiertas y que condicionan el diseño de la Fase 1.

**Estado de `NEEDS CLARIFICATION`**: ninguno abierto. Las cinco preguntas de la sesión de
clarificación del 2026-08-14 ya están respondidas en la spec; las decisiones de abajo son
consecuencia técnica de esas respuestas, no preguntas nuevas al usuario.

---

## D-01 — Mecanismo de sesión

**Decisión**: cookie de autenticación de ASP.NET Core (`HttpOnly`, `SameSite=Strict`,
`Secure` fuera de desarrollo local) con `ITicketStore` propio respaldado por una tabla `Sesiones`
en MySQL. `ExpireTimeSpan = 24 h` y `SlidingExpiration = true`. La cookie transporta solo
un identificador opaco de sesión; el estado vive en la base. `POST /api/auth/logout`
elimina la fila y llama a `SignOutAsync`.

**Rationale**: FR-005 exige que cerrar sesión **invalide la sesión en el servidor**, "de
modo que no pueda reutilizarse aunque el cliente conserve sus credenciales de sesión". Eso
descarta cualquier token autocontenido. FR-036 exige expiración por **inactividad** de 24 h
con renovación en cada operación, que es exactamente la semántica de `SlidingExpiration`.
Usar el pipeline de cookie authentication con un `ITicketStore` propio deja el manejo del
esquema, el renovado y el `401` al framework, y limita el código propio a tres operaciones
sobre una tabla.

**Alternativas consideradas**:

- *JWT en cookie o en `Authorization`*: no se puede invalidar en el servidor sin agregar
  igualmente una lista de revocación en base, con lo que se paga el costo del token
  autocontenido sin obtener su beneficio. Rechazada por FR-005.
- *Cookie de autenticación sin `ITicketStore`* (ticket cifrado en la propia cookie): el
  servidor no tiene registro de la sesión, así que el logout solo borra la cookie del
  cliente. Rechazada por FR-005.
- *ASP.NET Core Identity completo*: trae confirmación de email, 2FA, roles, recuperación de
  contraseña y lockout con su propio esquema — todo fuera de alcance según el PRD, y la
  parte que sí se usa (hash) no cumple el Principio IV. Rechazada por Principio III.

---

## D-02 — Hash de contraseñas

**Decisión**: Argon2id vía `Konscious.Security.Cryptography.Argon2`, con salt aleatorio de
16 bytes por usuario, hash de 32 bytes y parámetros iniciales `memory = 19 MiB`,
`iterations = 2`, `parallelism = 1` (perfil de referencia de OWASP para Argon2id). El
registro almacenado guarda algoritmo y parámetros junto al hash, para poder subirlos
después sin invalidar las cuentas existentes.

**Rationale**: la constitución (Principio IV) y FR-035 nombran bcrypt o argon2. Entre los
dos, argon2 es el único compatible con FR-037, que admite contraseñas de hasta 128
caracteres.

**Alternativas consideradas**:

- *bcrypt (`BCrypt.Net-Next`)*: trunca la entrada a 72 bytes. Con contraseñas de hasta 128
  caracteres, dos contraseñas distintas que compartan los primeros 72 bytes pasarían a ser
  equivalentes — un debilitamiento silencioso. Rechazada por FR-037.
- *PBKDF2 (`Microsoft.AspNetCore.Identity.PasswordHasher`)*: viene en el framework, pero no
  es ninguno de los dos algoritmos que exige la constitución. Rechazada por Principio IV.

---

## D-03 — Bloqueo por intentos fallidos (FR-047)

**Decisión**: contador `IntentosFallidos` y marca `BloqueadoHasta` en la fila del usuario.
Un login fallido incrementa el contador; al llegar a 5 se fija `BloqueadoHasta = ahora +
15 min`. Un login exitoso lo resetea a 0. Mientras `BloqueadoHasta` esté vigente se rechaza
todo intento, incluso con la contraseña correcta (AC-54). Para un email inexistente no hay
nada que contar: se ejecuta igualmente una verificación Argon2 contra un hash señuelo fijo
y se devuelve el mismo error genérico.

**Rationale**: AC-54 define el bloqueo "sobre un mismo email", no sobre una IP, así que el
estado natural es la fila del usuario. El hash señuelo evita que el tiempo de respuesta
delate si el email existe, lo que reabriría por un canal lateral justo lo que FR-043 cierra
en el mensaje.

**Alternativas consideradas**:

- *Contador en memoria (`IMemoryCache`)*: se pierde al reiniciar el proceso, así que el
  bloqueo de 15 minutos no sobrevive a un reinicio. Rechazada por AC-54.
- *Tabla aparte de intentos, con una fila por intento*: permitiría auditoría, pero el
  registro de eventos de seguridad está explícitamente excluido en la spec ("Exclusiones
  adicionales"). Rechazada por Principio III.
- *Rate limiting por IP con `Microsoft.AspNetCore.RateLimiting`*: mide otra cosa; no cumple
  "sobre un mismo email" y castiga a varios usuarios detrás de una misma NAT.

---

## D-04 — Aislamiento por usuario en la capa de datos (Principio I)

**Decisión**: `HasQueryFilter(e => e.UsuarioId == _contexto.UsuarioId)` sobre `Movimiento`
y sobre las categorías propias, con `IContextoDeUsuario` inyectado en el `DbContext` y
resuelto desde el ticket de sesión. Ningún DTO de entrada tiene campo `usuarioId`: el
propietario se asigna en el servidor al persistir (FR-004, AC-08). Un `GET`, `PUT` o
`DELETE` sobre un identificador ajeno no encuentra fila por efecto del filtro y devuelve
`404`, idéntico al de un identificador inexistente (FR-004, AC-07).

**Rationale**: el filtro global convierte el aislamiento en el comportamiento por defecto
de toda consulta, incluidas las que se escriban después. Olvidar un `Where` deja de ser
posible; habría que escribir `IgnoreQueryFilters()` a propósito. Para el principio marcado
NO NEGOCIABLE, el default seguro vale más que la disciplina.

**Alternativas consideradas**:

- *`Where(m => m.UsuarioId == actual)` explícito en cada consulta*: correcto pero frágil;
  una consulta nueva que lo omita filtra datos y compila igual.
- *Un schema o una base por usuario*: aislamiento fuerte a costa de migraciones por cuenta
  y agregaciones imposibles. Desproporcionado para el alcance del PRD.

**Consecuencia para tests**: cada endpoint que toca datos de usuario lleva su test con dos
usuarios, verificando tanto la respuesta `404` como que el recurso ajeno quedó sin cambios.

---

## D-05 — "Hoy" y el mes actual en la zona horaria del usuario (FR-039)

**Decisión**: el frontend envía en cada request el identificador IANA de su zona
(`Intl.DateTimeFormat().resolvedOptions().timeZone`) en el header `X-Client-Timezone`. El
servidor resuelve con `TimeZoneInfo.FindSystemTimeZoneById` el "hoy" del usuario y los
límites del mes actual. Si el header falta o no resuelve, cae a UTC. Ese "hoy" alimenta el
default de fecha (FR-016), el rechazo de fechas futuras (FR-045), el rango por defecto del
listado (FR-025) y el mes del resumen (FR-032).

**Rationale**: FR-039 exige explícitamente que "hoy" y el mes se resuelvan en la zona local
del usuario y **no** en la del servidor. El header es la única forma de que el servidor
conozca esa zona, y .NET 8+ acepta identificadores IANA también en Windows, así que el
mismo código sirve en ambas plataformas de desarrollo.

**Alternativas consideradas**:

- *Que el cliente mande su "hoy" ya calculado como fecha*: el cliente podría declarar una
  fecha futura y saltear FR-045. La zona horaria, en cambio, solo puede correr el límite un
  día y sigue siendo una fecha real en algún lugar del mundo.
- *Guardar la zona en el perfil del usuario*: agrega una preferencia que ningún RF pide, y
  queda desactualizada cuando la persona viaja. Rechazada por Principio III.
- *Resolver todo en UTC*: viola FR-039 y rompe el caso "carga cerca de medianoche" listado
  en Edge Cases.

---

## D-06 — Tipo y precisión del monto (FR-017)

**Decisión**: `decimal` en C# y `DECIMAL(17,4)` en MySQL — 13 dígitos enteros más 4
decimales. La validación de negocio es más estricta que la columna: el monto debe ser
mayor a cero, tener a lo sumo `Moneda.Decimales` decimales y no más de 13 dígitos enteros.

**Rationale**: la aclaración de sesión fija 13 enteros más los decimales de la moneda. La
escala 4 en la columna cubre las monedas ISO 4217 de 3 y 4 decimales que podrían sumarse al
catálogo más adelante (FR-012) sin migrar la tabla, mientras que la validación por moneda
—que lee `Decimales` de la fila— impide cargar centésimas en una moneda sin centavos. El
Principio V prohíbe punto flotante en cualquier punto de la cadena.

**Alternativas consideradas**:

- *Enteros en la mínima unidad (centavos)*: exacto, pero el factor de escala depende de
  `Decimales`, así que cambiar los decimales de una moneda reinterpretaría los montos ya
  guardados; la spec excluye ese cambio, pero el diseño quedaría con una bomba de tiempo.
- *`DECIMAL(15,2)`*: fija dos decimales para todas las monedas y contradice tanto FR-011
  como el supuesto explícito de la spec sobre monedas sin centavos.
- *`double`/`float`*: prohibido por el Principio V.

---

## D-07 — Orden y paginación del listado (FR-038, FR-041)

**Decisión**: orden `Fecha DESC, Id DESC`. Paginación por offset (`Skip/Take`) con páginas
de 50 y un `COUNT(*)` sobre el mismo filtro para informar el total. Índice
`(UsuarioId, Fecha DESC, Id DESC)` en `Movimientos`. Los filtros se aplican antes de
paginar; cambiar cualquier filtro devuelve a la página 1 (estado del frontend).

**Rationale**: `Id DESC` es el desempate único y estable que pide FR-041 — sin él, dos
movimientos de la misma fecha pueden repetirse u omitirse al cambiar de página. El
identificador es autoincremental, así que el orden secundario es determinístico. Con 10 000
filas por usuario como techo declarado, el offset no llega a ser un problema: la última
página salta 9 950 filas de un índice que ya está ordenado como la consulta.

**Alternativas consideradas**:

- *Keyset pagination (`WHERE (fecha, id) < (…)`)*: escala mejor, pero no permite saltar a
  una página arbitraria, que es lo que pide "navegar entre páginas". Innecesario en este
  volumen.
- *Paginar en el cliente*: contradice la aclaración de sesión y RNF-01; obligaría a traer
  10 000 filas por consulta.

---

## D-08 — Agregación del dashboard (FR-028, FR-029, Principio V)

**Decisión**: dos consultas EF Core con `GroupBy` traducidas a SQL. La primera agrupa los
gastos por `(CategoriaId, MonedaCodigo)` y suma; la segunda agrupa todos los movimientos
por `(MonedaCodigo, Tipo)` y suma, y el balance por moneda se arma restando gastos a
ingresos sobre ese resultado ya agregado. Ambas respetan el filtro vigente de fechas y
moneda, y el filtro global por usuario. Índice de apoyo:
`(UsuarioId, Fecha, MonedaCodigo, Tipo)`.

**Rationale**: el Principio V exige que los totales se agreguen en la base, no en el
frontend, y es lo que hace alcanzables SC-001 y SC-002. Agrupar por moneda en la clave, y
no por categoría sola, es lo que garantiza estructuralmente SC-007: no existe una suma que
mezcle monedas porque la moneda es parte de la clave de agrupación.

**Verificado con EXPLAIN el 2026-08-16 (T119)**: el índice original
`(UsuarioId, Fecha, MonedaCodigo, Tipo)` **no se usaba**: MySQL elegía escaneo completo de
tabla (`type: ALL`, `key: NULL`). El orden era el problema. `Fecha` se compara por rango y
`Tipo` por igualdad, y un rango corta el uso de las columnas que vengan después, así que el
filtro por tipo quedaba fuera del índice; además `CategoriaId` y `Monto` no estaban, con lo
que el `GROUP BY` y el `SUM` obligaban a leer la tabla.

Se reemplazó por `(UsuarioId, Tipo, Fecha, CategoriaId, MonedaCodigo, Monto)`: igualdades
primero, rango después, y las columnas de agrupación y suma adentro. Las dos agregaciones
pasaron a `range`/`ref` con `Using index` —índice cubridor, sin acceso a filas— y el p95 del
dashboard con 10 000 movimientos bajó de 41,8 ms a 26,6 ms.

Con 10 000 filas la diferencia no compromete SC-002, que tiene 4 s de presupuesto. Se
corrigió igual porque el escaneo completo crece con la tabla y el índice no.

**Alternativas consideradas**:

- *Traer los movimientos filtrados y sumar en C# o en React*: prohibido por el Principio V,
  y con 10 000 filas rompe el presupuesto de 4 s.
- *Vistas materializadas o tabla de totales precalculados*: complejidad de invalidación
  ante cada alta, edición y borrado (AC-19, AC-20, AC-21, AC-47) sin necesidad demostrada
  en este volumen.

---

## D-09 — Catálogo de monedas como dato (FR-012, SC-008)

**Decisión**: tabla `Monedas` con `Codigo` (ISO 4217, PK de tres letras), `NombreParaMostrar`
(único), `Decimales` y `EsPredeterminada`, sembrada con ARS y USD. Un índice único filtrado
sobre `EsPredeterminada` garantiza que haya exactamente una. El frontend obtiene el catálogo
de `GET /api/monedas` y no contiene ninguna lista de monedas. La validación de decimales lee
`Decimales` de la fila.

**Rationale**: SC-008 exige que sumar una moneda no requiera cambio de código, y AC-49 lo
verifica de punta a punta. Que la cantidad de decimales sea columna y no constante es lo que
lo hace cierto también en la validación del monto (Principio V).

**Alternativas consideradas**:

- *`enum` de monedas en C#*: cada moneda nueva sería una recompilación. Rechazada por
  SC-008.
- *Catálogo en `appsettings.json`*: sigue siendo un archivo versionado y desplegado con la
  aplicación, y deja la validación de la clave foránea de `Movimientos` sin respaldo en la
  base.

---

## D-10 — Categorías predefinidas y baja lógica (FR-006, FR-009)

**Decisión**: una sola tabla `Categorias` con `UsuarioId` anulable: `NULL` identifica a las
predefinidas del sistema, compartidas por todos los usuarios y no modificables (FR-006,
AC-11). `Activa` es un booleano; la baja de una categoría propia lo pone en `false` y
conserva la fila y su nombre (FR-009, AC-14). Índice único
`(UsuarioId, Tipo, Nombre)` para las categorías propias. El selector del formulario ofrece
solo activas del tipo en curso (FR-010); el listado y el dashboard siguen resolviendo el
nombre por la clave foránea, así que una categoría dada de baja sigue mostrándose y sumando.

**Rationale**: la baja lógica es lo que sostiene AC-14 sin duplicar el nombre en cada
movimiento. Una sola tabla con `UsuarioId` anulable evita duplicar el modelo y hace que la
consulta del selector sea un único `WHERE UsuarioId IS NULL OR UsuarioId = @actual`.

**Alternativas consideradas**:

- *Tablas separadas para predefinidas y propias*: obliga a una unión en cada consulta y a
  dos claves foráneas —o a una polimórfica— desde `Movimientos`.
- *Copiar las categorías predefinidas a cada usuario en el alta*: permitiría que el usuario
  las edite, que es justo lo que AC-11 prohíbe.
- *Borrado físico con el nombre desnormalizado en el movimiento*: rompe AC-13, donde
  renombrar una categoría debe reflejarse en los movimientos ya registrados.

**Nota sobre el filtro global**: `Categoria` no puede llevar el mismo `HasQueryFilter` que
`Movimiento`, porque las predefinidas deben ser visibles para todos. Su filtro es
`c.UsuarioId == null || c.UsuarioId == _contexto.UsuarioId`, y las mutaciones verifican
además `UsuarioId == actual` para que AC-11 y el aislamiento de categorías propias se
cumplan por separado.

---

## D-11 — Estrategia de tests

**Decisión**: los tests de integración y de aislamiento corren con `WebApplicationFactory`
contra un MySQL real, en el schema `gestiongastos_test`, aplicando migraciones al iniciar y
limpiando entre tests dentro de una transacción. Las validaciones puras (monto, email,
fecha, nota) van en tests unitarios sin base. El frontend prueba con Vitest + Testing
Library: los componentes de formulario, filtro y paginación contra un cliente HTTP simulado.

**Rationale**: el diseño depende de comportamientos que el proveedor en memoria de EF Core
no reproduce — `DECIMAL` con escala, `GroupBy` traducido a SQL, índices únicos, colación de
la columna de email. Probar contra el proveedor en memoria daría verde con consultas que
fallan contra MySQL, justo en las dos áreas que la constitución marca como críticas
(Principios I y V).

**Alternativas consideradas**:

- *`Microsoft.EntityFrameworkCore.InMemory`*: no valida restricciones únicas ni traduce
  `GroupBy` igual; los tests de aislamiento y de totales perderían sentido.
- *SQLite en memoria*: más fiel que InMemory, pero difiere de MySQL en tipos decimales y en
  colación, que es lo que sostiene FR-040.
- *Testcontainers*: la reproducibilidad es mejor, pero agrega Docker como requisito de
  desarrollo, cosa que ni la constitución ni `AGENTS.md` contemplan; el MySQL 8.4.5 local ya
  está declarado como parte del entorno.

---

## D-12 — Rechazo de peticiones de terceros (FR-056)

**Decisión**: cookie de sesión con `SameSite=Strict` (D-01) más un middleware que, en
`POST`, `PUT` y `DELETE`, verifica que la petición provenga de la propia aplicación: acepta
`Sec-Fetch-Site: same-origin` o, en su defecto, un `Origin` que coincida con el origen
configurado del frontend. Si no, responde `403` antes de tocar dato alguno. Se aplica
también a `registro` y `login`, no solo a las rutas autenticadas.

**Rationale**: el Principio I exige que ninguna operación actúe sobre datos de un usuario
sin que él la haya iniciado. `SameSite=Strict` ya impide que el navegador adjunte la cookie
en una petición originada por otro sitio, pero es una garantía del cliente: la verificación
del lado del servidor es la que no depende de la versión del navegador. Incluir `login`
cierra el *login CSRF*, donde un tercero fuerza a la víctima a iniciar sesión con una cuenta
del atacante y así atribuirle sus movimientos.

**Alternativas consideradas**:

- *Token anti-CSRF de doble envío*: es la defensa canónica y no depende del origen, pero
  agrega un endpoint de emisión, estado en el cliente y un modo de fallo nuevo (token
  vencido con sesión válida). Con `SameSite=Strict` disponible, no aporta cobertura extra
  en este diseño de un solo origen.
- *Confiar solo en `SameSite=Strict`*: deja la defensa entera en manos del navegador y no
  produce ninguna señal verificable del lado del servidor. Rechazada porque el Principio I
  no admite una garantía que no podamos testear.
- *Mantener `SameSite=Lax`*: `Lax` sí adjunta la cookie en navegaciones de alto nivel con
  `GET`, y no protege entre puertos del mismo sitio —`localhost:5173` y `localhost:5157` son
  same-site—, que es exactamente el entorno de desarrollo del proyecto.

**Consecuencia**: si alguna vez el frontend y la API quedan en dominios distintos,
`SameSite=Strict` deja de enviar la cookie y hay que pasar al token de doble envío. Está
anotado acá para que el cambio no se descubra en producción.

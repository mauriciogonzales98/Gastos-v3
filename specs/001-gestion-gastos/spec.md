# Feature Specification: Gestión de Gastos Personales

**Feature Branch**: `001-gestion-gastos`

**Created**: 2026-08-14

**Status**: Draft

**Input**: User description: "crea el spec basandote en @PRD.md"

**Fuente**: [`PRD.md`](../../PRD.md) (PRD-001, versión 4). Cada requerimiento de esta spec
cita el RF/RNF del PRD que implementa, y cada escenario de aceptación cita su AC, según
el Principio III de la constitución del proyecto.

## Clarifications

### Session 2026-08-14

- Q: ¿Cómo se comporta el listado de movimientos con volúmenes grandes (hasta 10 000)? → A: Paginado del servidor con tamaño de página fijo (50) y navegación entre páginas
- Q: ¿Qué contraseña se acepta al crear una cuenta? → A: Mínimo 8 caracteres, sin reglas de composición
- Q: ¿Respecto de qué reloj se resuelven "hoy" y "mes actual"? → A: Zona horaria local del navegador; la fecha se guarda como fecha de calendario sin hora
- Q: ¿Cuál es el límite superior y la precisión del monto? → A: Hasta 13 dígitos enteros más los decimales de la moneda (máximo 15 dígitos significativos)
- Q: ¿Cuándo dos emails son el mismo a efectos de unicidad y login? → A: El email se normaliza (minúsculas, sin espacios al borde); unicidad y login son insensibles a mayúsculas

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Cuenta propia y datos privados (Priority: P1)

Una persona crea su cuenta con email y contraseña, inicia sesión y accede a la
aplicación. Todo lo que carga es suyo y solo suyo: ninguna otra cuenta ve, modifica ni
borra sus movimientos o categorías. Puede cerrar sesión cuando quiere.

**Why this priority**: son finanzas personales. Sin aislamiento verificado, cualquier otra
funcionalidad expone información privada de forma irreversible. Es la base sobre la que se
apoyan todas las demás historias y el Principio I (NO NEGOCIABLE) de la constitución.

**Independent Test**: se puede probar por completo creando dos cuentas, cargando datos en
cada una y verificando que ninguna ve ni puede tocar los datos de la otra, incluso
apuntando directamente al identificador del recurso ajeno, ni forzando la operación desde
otro sitio. Se completa recorriendo el ciclo de la sesión: aterrizaje tras autenticar,
bloqueo por intentos fallidos, vencimiento por inactividad y cierre que invalida del lado
del servidor. Entrega valor por sí sola: una cuenta personal privada.

**Acceptance Scenarios**:

1. **Given** un email no registrado, **When** la persona completa email y contraseña y
   confirma el alta, **Then** la cuenta queda creada y puede iniciar sesión con esas
   credenciales. *(AC-01)*
2. **Given** un email ya registrado, **When** otro intento de alta usa el mismo email
   —incluso escrito con otras mayúsculas o con espacios al borde—, **Then** el sistema
   rechaza el alta y la cantidad de cuentas con ese email sigue siendo una.
   *(AC-02, FR-040)*
3. **Given** un usuario registrado, **When** ingresa email y contraseña correctos,
   **Then** el sistema inicia sesión y lo lleva a la pantalla principal. *(AC-03)*
4. **Given** un usuario registrado, **When** ingresa credenciales incorrectas, **Then** el
   sistema rechaza el acceso y no inicia sesión. *(AC-04)*
5. **Given** un usuario no autenticado, **When** intenta acceder a cualquier pantalla o
   acción, **Then** el sistema lo redirige a login/registro sin ejecutar la acción.
   *(AC-05)*
6. **Given** dos usuarios con movimientos propios, **When** el usuario A inicia sesión,
   **Then** el listado y el dashboard muestran únicamente movimientos de A y ninguno de B.
   *(AC-06)*
7. **Given** un movimiento del usuario B, **When** el usuario A intenta consultarlo,
   modificarlo o eliminarlo indicando su identificador directamente, **Then** el sistema
   deniega la operación con una respuesta indistinguible de la de un recurso inexistente, y
   el movimiento de B queda sin cambios. *(AC-07, FR-004)*
8. **Given** una categoría propia del usuario B, **When** el usuario A intenta consultarla,
   modificarla o eliminarla indicando su identificador directamente, **Then** el sistema
   deniega la operación y la categoría de B queda sin cambios. *(FR-004)*
9. **Given** el usuario A con sesión iniciada, **When** intenta registrar un movimiento
   indicando al usuario B como propietario, **Then** el movimiento queda asociado a A y el
   listado de B no cambia. *(AC-08)*
10. **Given** un usuario con sesión iniciada, **When** cierra sesión, **Then** el sistema lo
    lleva a la pantalla de login, la sesión queda invalidada en el servidor y un nuevo
    intento de acceder vuelve a exigir autenticación. *(AC-09, FR-005)*
11. **Given** una cuenta recién creada, **When** se inspecciona el registro del usuario
    almacenado, **Then** la contraseña no está en texto plano y su valor corresponde a un
    hash seguro. *(AC-35)*
12. **Given** una sesión iniciada sin actividad durante más de 24 h, **When** el usuario
    intenta acceder a una pantalla, **Then** el sistema exige autenticarse nuevamente.
    *(AC-36)*
13. **Given** una contraseña de menos de 8 caracteres, **When** la persona confirma el alta,
    **Then** el sistema rechaza el alta indicando el motivo y no se crea ninguna cuenta; con
    8 caracteres el alta se acepta aunque no tenga mayúsculas ni dígitos; una de más de 128
    caracteres también se rechaza. *(FR-037)*
14. **Given** un email no registrado y un email registrado con contraseña incorrecta,
    **When** se intenta iniciar sesión con cada uno, **Then** ambos intentos son rechazados
    con el mismo motivo, sin permitir distinguir si el email está registrado. *(FR-043)*
15. **Given** 5 intentos de login fallidos consecutivos sobre un mismo email, **When** se
    realiza un sexto intento —aun con la contraseña correcta—, **Then** el sistema lo
    rechaza y sigue rechazándolo durante al menos 15 minutos, con el mismo motivo.
    *(AC-54)*
16. **Given** un usuario que acaba de autenticarse, **When** el sistema lo lleva a la
    aplicación, **Then** aterriza en la pantalla principal con el resumen del mes, y desde
    ahí puede alcanzar el listado, el dashboard, las categorías, el alta de un movimiento y
    la acción de cerrar sesión. *(FR-060, FR-032)*
17. **Given** un formulario completo y una sesión que venció mientras se lo completaba,
    **When** la persona intenta guardar, **Then** el sistema no ejecuta la acción, exige
    autenticarse nuevamente y, al volver, los datos tipeados siguen ahí para reintentar el
    guardado. *(FR-053, AC-36)*
18. **Given** una sesión abierta, **When** un sitio de terceros intenta ejecutar en su
    nombre un alta, una modificación o una eliminación, **Then** el sistema rechaza la
    operación sin tocar ningún dato. *(FR-056)*

---

### User Story 2 - Registrar un gasto o un ingreso en segundos (Priority: P2)

La persona abre el formulario, escribe el monto, elige la categoría y guarda. La fecha
viene con el día de hoy y la moneda con la predeterminada, así que en el caso más común no
toca ninguno de los dos. Si quiere, agrega una nota corta para recordar en qué fue el
gasto.

**Why this priority**: es el problema que la aplicación existe para resolver. Sin carga
rápida no hay datos, y sin datos no hay nada que consultar ni graficar.

**Independent Test**: se puede probar cargando un gasto y un ingreso con los valores
mínimos y verificando que quedan registrados con la fecha de hoy y la moneda
predeterminada, y que los montos inválidos, las monedas fuera del catálogo, la falta de
categoría y las notas demasiado largas se rechazan sin crear nada.

**Acceptance Scenarios**:

1. **Given** monto, categoría y fecha de un gasto completos y una moneda del catálogo
   elegida explícitamente —distinta de la predeterminada—, **When** la persona guarda,
   **Then** el gasto queda registrado en esa moneda y se muestra en esa moneda.
   *(AC-15, AC-37)*
2. **Given** monto, moneda, categoría y fecha de un ingreso completos, **When** la persona
   guarda, **Then** el ingreso queda registrado en la moneda elegida. *(AC-16)*
3. **Given** monto y categoría completos sin tocar el campo fecha, **When** guarda,
   **Then** el movimiento queda registrado con la fecha del día actual. *(AC-17)*
4. **Given** monto y categoría completos sin tocar el campo moneda, **When** guarda,
   **Then** el movimiento queda registrado en la moneda predeterminada del catálogo.
   *(AC-38)*
5. **Given** un monto vacío, igual o menor a cero, o con más decimales de los que admite su
   moneda, **When** intenta guardar, **Then** el sistema rechaza el guardado, muestra el
   motivo y no se crea ningún movimiento. *(AC-18)*
6. **Given** un formulario sin categoría seleccionada, **When** intenta guardar, **Then**
   el sistema rechaza el guardado, muestra el motivo y no se crea ningún movimiento.
   *(AC-40)*
7. **Given** una moneda que no está en el catálogo, **When** intenta guardar, **Then** el
   sistema rechaza el guardado, muestra el motivo y no se crea ningún movimiento. *(AC-39)*
8. **Given** un usuario recién registrado sin categorías propias, **When** abre el
   formulario de un gasto, **Then** el selector ofrece las categorías predefinidas de tipo
   gasto y ninguna de tipo ingreso. *(AC-10)*
9. **Given** un usuario autenticado, **When** abre el formulario de registro, **Then** el
   selector de moneda ofrece exactamente las monedas del catálogo y exactamente una figura
   como predeterminada. *(AC-48)*
10. **Given** monto, categoría y una nota completos, **When** guarda, **Then** el
    movimiento queda registrado con esa nota. *(AC-50)*
11. **Given** la nota vacía, **When** guarda, **Then** el movimiento se registra sin nota y
    se muestra sin error ni texto de relleno. *(AC-51)*
12. **Given** una nota de más de 120 caracteres, **When** intenta guardar, **Then** el
    sistema rechaza el guardado, muestra el motivo y no se crea ningún movimiento.
    *(AC-52)*
13. **Given** el formulario de registro recién abierto, **When** la persona lo observa,
    **Then** el tipo viene seleccionado en "gasto" y el selector de categoría ofrece
    únicamente categorías de gasto; al cambiar el tipo a "ingreso", el selector pasa a
    ofrecer únicamente categorías de ingreso. *(FR-044, AC-10)*
14. **Given** una fecha posterior al día actual, **When** intenta guardar, **Then** el
    sistema rechaza el guardado, muestra el motivo y no se crea ningún movimiento.
    *(FR-045)*
15. **Given** una moneda agregada al catálogo únicamente como dato, **When** la persona
    abre el formulario de registro, **Then** esa moneda aparece y permite registrar un
    movimiento con ella, sin haber modificado el código de la aplicación. *(AC-49)*
16. **Given** el formulario de registro, **When** se lo recorre y envía usando únicamente el
    teclado, **Then** se puede completar y guardar un movimiento, y cada control recorrido
    muestra foco visible y tiene una etiqueta asociada. *(AC-55)*
17. **Given** un movimiento recién guardado con éxito, **When** la persona observa la
    pantalla, **Then** ve una confirmación visible del guardado y el formulario queda con
    monto y nota vacíos y con el tipo, la fecha, la moneda y la categoría que acaba de usar,
    listo para cargar otro. *(FR-052)*
18. **Given** un formulario con el monto y la nota inválidos a la vez, **When** intenta
    guardar, **Then** el sistema indica el motivo de cada uno junto al campo que lo origina y
    no crea ningún movimiento. *(FR-052, FR-022)*

---

### User Story 3 - Consultar y corregir el historial (Priority: P3)

La persona abre el listado y ve sus movimientos del mes con su monto, su moneda, su
categoría, su fecha y su nota. Filtra por rango de fechas, por categoría o por moneda para
encontrar algo puntual, y corrige o borra lo que cargó mal.

**Why this priority**: sin consulta, los datos cargados no devuelven nada al usuario; sin
corrección, un error de carga queda para siempre y contamina los totales. Depende de que
existan movimientos (US2).

**Independent Test**: se puede probar cargando movimientos en distintas fechas, categorías
y monedas, y verificando que cada filtro devuelve exactamente el subconjunto esperado, y
que editar o eliminar un movimiento cambia el listado en consecuencia.

**Acceptance Scenarios**:

1. **Given** gastos e ingresos dentro del período vigente del filtro, **When** la persona
   abre el listado, **Then** ve todos esos movimientos individuales, tanto gastos como
   ingresos. *(AC-22)*
2. **Given** que no aplica ningún filtro de fecha, **When** abre el listado, **Then** ve
   únicamente los movimientos cuya fecha cae dentro del mes actual. *(AC-25)*
3. **Given** un rango de fechas seleccionado, **When** aplica el filtro, **Then** el
   listado muestra únicamente los movimientos dentro de ese rango, incluidos sus extremos.
   *(AC-26)*
4. **Given** una categoría seleccionada, **When** aplica el filtro, **Then** el listado
   muestra únicamente movimientos de esa categoría. *(AC-23)*
5. **Given** que no aplica filtro de categoría, **When** abre el listado, **Then** ve
   movimientos de todas sus categorías. *(AC-24)*
6. **Given** dos movimientos del mismo monto, uno en cada moneda, **When** abre el listado,
   **Then** cada fila indica en qué moneda está su monto. *(AC-44)*
7. **Given** que filtra el listado por una moneda, **When** aplica el filtro, **Then** ve
   únicamente movimientos de esa moneda; sin filtro de moneda ve los de todas. *(AC-45)*
8. **Given** un movimiento propio con nota, **When** abre el listado, **Then** ve la nota
   junto al movimiento. *(AC-50)*
9. **Given** un movimiento propio ya registrado, **When** modifica su monto y guarda,
   **Then** el listado refleja el monto nuevo y no el anterior. *(AC-19)*
10. **Given** un movimiento propio ya registrado, **When** cambia su categoría y su fecha y
    guarda, **Then** aparece en el listado solo si su fecha nueva cae dentro del período
    filtrado. *(AC-20)*
11. **Given** un movimiento propio con nota, **When** la edita o la borra y guarda,
    **Then** el listado refleja el valor nuevo. *(AC-53)*
12. **Given** un movimiento propio cuya categoría fue dada de baja, **When** modifica
    únicamente su monto y guarda, **Then** el sistema acepta el cambio y el movimiento
    conserva esa categoría; **When** en cambio intenta asignarle otra categoría dada de
    baja, **Then** el sistema lo rechaza indicando el motivo. *(FR-049)*
13. **Given** un movimiento propio ya registrado, **When** solicita eliminarlo, **Then** el
    sistema pide confirmación explícita y, una vez confirmada, el movimiento deja de
    aparecer en el listado; si la cancela, el movimiento permanece. *(AC-21, FR-046)*
14. **Given** más de 50 movimientos que cumplen el filtro, **When** abre el listado,
    **Then** ve los 50 más recientes por fecha, la cantidad total de movimientos que cumplen
    el filtro y puede navegar a la página siguiente para ver los restantes, sin repetidos ni
    faltantes, incluso entre movimientos de la misma fecha. *(FR-038, FR-041)*
15. **Given** que está en una página distinta de la primera, **When** cambia cualquier
    filtro, **Then** el listado vuelve a la primera página del resultado nuevo; al navegar
    entre páginas los filtros vigentes se mantienen. *(FR-038)*

---

### User Story 4 - Entender en qué se va la plata (Priority: P4)

La persona entra a la pantalla principal y ve cuánto ingresó y cuánto gastó este mes, por
moneda. En el dashboard ve sus gastos abiertos por categoría, representados gráficamente, y
el balance de cada moneda. Puede acotar el período y quedarse con una sola moneda.

**Why this priority**: es la respuesta a las dos preguntas del usuario (*en qué se me va la
plata* y *cómo vengo este mes*), pero requiere que ya existan movimientos cargados y
corregidos.

**Independent Test**: se puede probar cargando gastos e ingresos conocidos en dos monedas y
verificando que cada total, subtotal y balance mostrado es exactamente la suma esperada de
su moneda, y que los filtros de fecha y moneda recortan esos números de forma consistente.

**Acceptance Scenarios**:

1. **Given** gastos en distintas categorías, **When** la persona abre el dashboard,
   **Then** el total de cada categoría es igual a la suma de los gastos de esa categoría en
   el período filtrado, representado gráficamente. *(AC-27)*
2. **Given** gastos e ingresos cargados, **When** abre el dashboard, **Then** el balance de
   cada moneda es igual a sus ingresos menos sus gastos dentro del período filtrado.
   *(AC-28)*
3. **Given** un rango de fechas seleccionado en el dashboard, **When** lo aplica, **Then**
   los totales por categoría y los balances se calculan solo con los movimientos dentro de
   ese rango, incluidos sus extremos. *(AC-29)*
4. **Given** gastos e ingresos del mes actual, **When** entra a la pantalla principal,
   **Then** el total ingresado y el total gastado de cada moneda coinciden con los del
   dashboard filtrado por el mes actual. *(AC-30)*
5. **Given** gastos en dos monedas en una misma categoría y período, **When** abre el
   dashboard, **Then** el total de cada moneda es la suma de los gastos de esa moneda y
   ningún total incluye montos de la otra. *(AC-41)*
6. **Given** ingresos y gastos en dos monedas en el período filtrado, **When** abre el
   dashboard, **Then** ve un balance por moneda y ninguno mezcla las dos. *(AC-42)*
7. **Given** ingresos y gastos en dos monedas en el mes actual, **When** entra a la
   pantalla principal, **Then** ve el total ingresado y el total gastado de cada moneda por
   separado. *(AC-43)*
8. **Given** que filtra el dashboard por una moneda, **When** aplica el filtro, **Then**
   los totales por categoría y el balance son únicamente los de esa moneda; sin filtro ve
   los de todas. *(AC-46)*
9. **Given** un usuario sin ningún movimiento en el período filtrado, **When** abre la
   pantalla principal y el dashboard, **Then** los totales y el balance se muestran en cero
   para cada moneda, el gráfico indica que no hay datos y no aparece ningún mensaje de
   error. *(AC-31)*
10. **Given** un movimiento registrado en una moneda, **When** la persona cambia su moneda
    y guarda, **Then** su monto deja de sumar en los totales de la moneda anterior y suma
    en los de la nueva. *(AC-47)*
11. **Given** un movimiento propio, **When** modifica su monto o lo elimina, **Then** los
    totales por categoría y el balance del dashboard reflejan el cambio. *(AC-19, AC-21)*
12. **Given** un movimiento propio, **When** cambia su categoría, **Then** su monto deja de
    sumar en el total de la categoría anterior y suma en el de la nueva. *(AC-20)*
13. **Given** gastos en varias categorías y una moneda cuyos gastos superan a sus ingresos,
    **When** abre el dashboard, **Then** las categorías aparecen ordenadas por su total
    descendente y el balance negativo se muestra con su signo, distinguible de uno positivo
    sin depender del color. *(FR-059)*

---

### User Story 5 - Personalizar la categorización (Priority: P5)

Cuando las categorías predefinidas no alcanzan, la persona crea las suyas, les cambia el
nombre o deja de usarlas. Lo que ya registró con una categoría dada de baja no se pierde ni
desaparece de los totales.

**Why this priority**: mejora la calidad del análisis, pero la aplicación es usable sin
esto gracias al catálogo predefinido. Es la historia con menos riesgo de bloquear al
usuario.

**Independent Test**: se puede probar creando una categoría propia, usándola en un
movimiento, renombrándola y dándola de baja, y verificando en cada paso el formulario, el
listado y el dashboard.

**Acceptance Scenarios**:

1. **Given** un usuario autenticado, **When** crea una categoría propia de tipo gasto,
   **Then** esa categoría aparece en su selector de gastos y no aparece para ningún otro
   usuario. *(AC-12)*
2. **Given** una categoría propia con movimientos asociados, **When** cambia su nombre,
   **Then** el listado y el dashboard muestran el nombre nuevo en esos movimientos.
   *(AC-13)*
3. **Given** una categoría propia con movimientos asociados, **When** la elimina, **Then**
   deja de ofrecerse en el formulario, los movimientos existentes siguen mostrando su
   nombre y sus montos siguen sumando en el total por categoría del dashboard. *(AC-14)*
4. **Given** una categoría predefinida del sistema, **When** intenta modificarla o
   eliminarla, **Then** el sistema rechaza la operación y la categoría queda sin cambios.
   *(AC-11)*

---

### Edge Cases

- **Sin datos**: un período filtrado sin movimientos muestra ceros por moneda y un gráfico
  que indica "sin datos", nunca un error ni una pantalla vacía sin explicación (AC-31).
- **Categoría dada de baja**: sigue apareciendo en los movimientos históricos y sumando en
  los totales, pero no se ofrece al cargar ni al filtrar (AC-14).
- **Movimiento de otro usuario por identificador directo**: la operación se deniega y el
  recurso ajeno queda intacto (AC-07).
- **Propietario indicado desde el cliente**: se ignora; el movimiento queda asociado a la
  sesión activa (AC-08).
- **Sesión vencida a mitad de una acción**: el sistema exige autenticarse de nuevo y no
  ejecuta la acción pendiente (AC-05, AC-36).
- **Monto en el límite**: cero y negativos se rechazan; 999.999.999.999,99 —13 enteros con
  los decimales que admite la moneda— se acepta, y un dígito entero más se rechaza
  indicando el motivo (AC-18, FR-017).
- **Nota en el límite**: 120 caracteres se acepta, 121 se rechaza (AC-52). Una nota de solo
  espacios se trata como vacía (AC-51).
- **Carga cerca de medianoche**: un movimiento registrado a última hora del día toma la
  fecha del día local del usuario, no la del reloj del servidor, y cae dentro del mes actual
  que muestran el listado y el resumen (FR-039).
- **Rango de fechas invertido** (fecha desde posterior a fecha hasta): el sistema lo rechaza
  indicando el motivo, en lugar de devolver una lista vacía sin explicación.
- **Rango de fechas de un solo día**: incluye los movimientos de ese día (AC-26).
- **Categoría de tipo distinto al movimiento**: no se ofrece en el selector y se rechaza si
  llega de todos modos (AC-10).
- **Categoría propia con nombre repetido**: se rechaza dentro del mismo usuario y tipo; dos
  usuarios distintos sí pueden tener una categoría con el mismo nombre.
- **Moneda del catálogo sin decimales**: el monto se valida con cero decimales, no con dos.
- **Cambio de moneda de un movimiento existente**: los totales de ambas monedas se
  recalculan (AC-47).

## Requirements *(mandatory)*

### Functional Requirements

#### Cuentas y autenticación (US1)

- **FR-001** *(RF-01)*: El sistema MUST permitir crear una cuenta indicando email y
  contraseña, rechazando el alta si el email ya está registrado. El email MUST tener formato
  de dirección de correo válida y MUST NOT superar los 254 caracteres.
- **FR-002** *(RF-02)*: El sistema MUST autenticar usuarios mediante email y contraseña.
- **FR-040**: El sistema MUST normalizar el email a minúsculas y sin espacios al comienzo ni
  al final antes de registrarlo o compararlo, de modo que la unicidad del alta y el login
  sean insensibles a mayúsculas. La contraseña MUST NOT normalizarse: se compara tal cual se
  ingresó (derivado de la aclaración de sesión 2026-08-14).
- **FR-003** *(RF-03)*: El sistema MUST requerir una sesión autenticada para acceder a
  cualquier pantalla o función de la aplicación.
- **FR-004** *(RF-04)*: El sistema MUST restringir el acceso de cada usuario exclusivamente
  a sus propios movimientos y categorías, determinando el propietario a partir de la sesión
  activa y nunca de un dato enviado por el cliente. La respuesta ante un recurso ajeno
  MUST ser indistinguible de la respuesta ante un recurso inexistente, de modo que no revele
  si el recurso existe.
- **FR-005** *(RF-05)*: El sistema MUST permitir al usuario cerrar su sesión. Cerrar sesión
  MUST invalidar la sesión en el servidor, de modo que no pueda reutilizarse aunque el
  cliente conserve sus credenciales de sesión.

#### Categorías (US2, US5)

- **FR-006** *(RF-06)*: El sistema MUST ofrecer un catálogo de categorías predefinidas, no
  modificables ni eliminables por el usuario, diferenciadas por tipo (gasto o ingreso).
- **FR-007** *(RF-07)*: El sistema MUST permitir al usuario crear categorías propias
  indicando nombre y tipo (gasto o ingreso).
- **FR-008** *(RF-08)*: El sistema MUST permitir al usuario modificar el nombre de una
  categoría propia.
- **FR-009** *(RF-09)*: El sistema MUST permitir eliminar una categoría propia mediante baja
  lógica, conservando su nombre en los movimientos ya registrados y su aporte a los totales.
- **FR-010**: El sistema MUST ofrecer, en el formulario de registro, únicamente las
  categorías activas del tipo que se está cargando (derivado de AC-10, AC-14).

#### Monedas (US2)

- **FR-011** *(RF-31)*: El sistema MUST ofrecer un catálogo de monedas no modificable desde
  la interfaz, que contiene inicialmente pesos y dólares, con exactamente una marcada como
  predeterminada. Cada moneda MUST identificarse por su código ISO 4217 de tres letras,
  único en el catálogo, y MUST tener un nombre para mostrar y su cantidad de decimales
  admitidos. El nombre para mostrar MUST ser único y no ambiguo dentro del catálogo
  ("Peso argentino", no "Peso").
- **FR-012** *(RF-32)*: El sistema MUST permitir sumar una moneda al catálogo sin modificar
  el código de la aplicación.
- **FR-013** *(RF-24, RF-26)*: El sistema MUST permitir registrar cada movimiento en una de
  las monedas del catálogo y MUST rechazar cualquier moneda que no esté en él.
- **FR-014** *(RF-25)*: El sistema MUST proponer la moneda predeterminada del catálogo como
  valor por defecto del campo moneda.

#### Registro de movimientos (US2, US3)

- **FR-015** *(RF-10, RF-11)*: El sistema MUST permitir registrar un gasto y un ingreso
  indicando monto, moneda, categoría y fecha mediante un formulario.
- **FR-016** *(RF-12)*: El sistema MUST proponer la fecha actual como valor por defecto del
  campo fecha, resuelta en la zona horaria local del usuario.
- **FR-039**: La fecha de un movimiento MUST ser una fecha de calendario sin hora ni zona
  horaria. "Hoy" y los límites del mes actual MUST resolverse en la zona horaria local del
  usuario, no en la del servidor (derivado de la aclaración de sesión 2026-08-14; aplica a
  FR-016, FR-025 y FR-032).
- **FR-017** *(RF-13)*: El sistema MUST rechazar el registro de un movimiento cuyo monto no
  sea un número mayor a cero con, como máximo, la cantidad de decimales que admite su
  moneda, y con no más de 13 dígitos en su parte entera (15 dígitos significativos en
  total). El monto MUST conservarse como valor decimal exacto, sin redondeos ni pérdida de
  precisión (derivado de la aclaración de sesión 2026-08-14).
- **FR-044**: El formulario de registro MUST ofrecer un selector de tipo (gasto o ingreso)
  con "gasto" como valor por defecto. El tipo elegido MUST determinar las categorías que
  ofrece el selector de categoría, y MUST NOT ser modificable una vez registrado el
  movimiento (coherente con FR-020, que no incluye el tipo entre los campos editables). La
  categoría de un movimiento MUST ser siempre del mismo tipo que el movimiento.
- **FR-045**: El sistema MUST rechazar el registro o la modificación de un movimiento con
  fecha posterior al día actual del usuario, indicando el motivo.
- **FR-018** *(RF-23)*: El sistema MUST rechazar el registro de un movimiento sin categoría
  asignada.
- **FR-019** *(RF-33)*: El sistema MUST permitir asociar a cada movimiento una nota
  descriptiva opcional de texto libre de hasta 120 caracteres, y mostrarla en el listado.
- **FR-020** *(RF-14)*: El sistema MUST permitir modificar el monto, la moneda, la categoría
  y la fecha de un movimiento propio ya registrado.
- **FR-021** *(RF-15)*: El sistema MUST permitir eliminar un movimiento propio ya
  registrado.
- **FR-046**: El sistema MUST pedir confirmación explícita antes de eliminar un movimiento o
  dar de baja una categoría propia, indicando qué se va a eliminar.
- **FR-049**: Al modificar un movimiento cuya categoría fue dada de baja, el sistema MUST
  permitir conservar esa categoría, de modo que los demás campos editables sigan siendo
  modificables (FR-020). La exigencia de que la categoría esté activa MUST aplicarse
  únicamente cuando la operación **cambia** la categoría del movimiento. El formulario de
  edición MUST mostrar la categoría vigente aunque esté dada de baja, indicándola como tal,
  y MUST NOT ofrecerla como opción elegible para otro movimiento (derivado de la
  interacción entre FR-009, FR-010, FR-020 y AC-14).
- **FR-022**: El sistema MUST indicar el motivo de todo rechazo de guardado y MUST NOT crear
  ni modificar ningún movimiento cuando rechaza (derivado de AC-18, AC-39, AC-40, AC-52).
- **FR-062**: El campo de monto MUST aceptar la coma como separador decimal y MUST NOT
  aceptar el punto como decimal, que queda reservado para los miles. Mientras se escribe, el
  sistema MUST mostrar el separador de miles según la convención local (`1.234.567,89`), y
  MUST enviar el monto a la API como decimal con punto, sin separadores de miles. El campo
  MUST abrir el teclado numérico en dispositivos táctiles (derivado de FR-017 y FR-051;
  sostiene SC-004 al reducir el error de tipeo en montos grandes).
- **FR-052**: Tras un guardado exitoso el sistema MUST mostrar una confirmación visible,
  distinta de la mera aparición del movimiento en el listado, y MUST dejar el formulario
  listo para cargar otro movimiento: los campos de monto y nota vuelven a estar vacíos, y
  tipo, fecha, moneda y categoría conservan lo último usado. Cuando varios campos son
  inválidos a la vez, el sistema MUST indicar el motivo de cada uno, junto al campo que lo
  origina (derivado de FR-015, FR-022 y SC-003; sostiene SC-004 en la carga sucesiva).

#### Listado de movimientos (US3)

- **FR-023** *(RF-16)*: El sistema MUST listar los movimientos individuales (gastos e
  ingresos) del usuario autenticado.
- **FR-024** *(RF-17)*: El sistema MUST permitir filtrar el listado por categoría, con
  "todas las categorías" como valor por defecto.
- **FR-025** *(RF-18)*: El sistema MUST permitir filtrar el listado por rango de fechas
  inclusivo en ambos extremos, con el mes actual como valor por defecto.
- **FR-026** *(RF-27)*: El sistema MUST mostrar la moneda de cada movimiento en el listado,
  identificada por su nombre para mostrar. El selector de moneda del formulario y los
  filtros por moneda MUST usar ese mismo nombre.
- **FR-027** *(RF-28)*: El sistema MUST permitir filtrar el listado por moneda, con "todas
  las monedas" como valor por defecto.
- **FR-051**: Todo monto, total, subtotal y balance mostrado MUST presentarse con
  exactamente la cantidad de decimales que define su moneda (FR-011), acompañado del nombre
  para mostrar de esa moneda, y MUST usar el mismo formato en el listado, en el dashboard y
  en la pantalla principal. El formato MUST derivarse del dato de la moneda y no de una
  constante del código, de modo que una moneda nueva se muestre correctamente sin cambios
  de código (coherente con FR-012 y SC-008; derivado de FR-026 y SC-007).
- **FR-038**: El sistema MUST devolver el listado paginado desde el servidor, con páginas de
  50 movimientos, MUST permitir navegar entre páginas y MUST informar cuántos movimientos
  cumplen el filtro. Los filtros se aplican antes de paginar, no sobre la página visible
  (derivado de la aclaración de sesión 2026-08-14 y de RNF-01). Los filtros vigentes MUST
  mantenerse al navegar entre páginas, y el listado MUST volver a la primera página cada vez
  que cambia cualquier filtro.
- **FR-041**: El sistema MUST ordenar el listado por fecha del movimiento descendente —el
  más reciente primero— y MUST aplicar un criterio de desempate único y estable entre
  movimientos de la misma fecha, de modo que el conjunto paginado no repita ni omita
  movimientos al navegar entre páginas.

#### Dashboard y resumen (US4)

- **FR-028** *(RF-19)*: El sistema MUST mostrar en el dashboard el total de gastos agrupado
  por categoría y por moneda, representado gráficamente.
- **FR-029** *(RF-20)*: El sistema MUST mostrar en el dashboard un balance por cada moneda,
  igual a sus ingresos menos sus gastos.
- **FR-030** *(RF-21)*: El sistema MUST permitir filtrar los datos del dashboard por rango
  de fechas, inclusivo en ambos extremos.
- **FR-031** *(RF-30)*: El sistema MUST permitir filtrar los datos del dashboard por moneda,
  con "todas las monedas" como valor por defecto.
- **FR-032** *(RF-22)*: El sistema MUST mostrar en la pantalla principal un resumen con el
  total ingresado y el total gastado del mes actual, discriminado por moneda.
- **FR-033** *(RF-29)*: El sistema MUST calcular todo total, subtotal y balance sumando
  únicamente montos de una misma moneda. MUST NOT existir conversión, cotización ni total
  consolidado entre monedas. Todo total, subtotal y balance MUST calcularse sobre la
  totalidad de los movimientos que cumplen el filtro vigente, con independencia de la
  paginación del listado y de qué movimientos estén visibles.
- **FR-034**: El sistema MUST mostrar cero, y no un error ni una pantalla vacía, cuando el
  período filtrado no contiene movimientos (derivado de AC-31).
- **FR-050**: La representación gráfica de los gastos por categoría (FR-028) MUST mostrar
  un elemento visual por cada par categoría-moneda del período filtrado, cuyo tamaño sea
  proporcional a su total. Cada elemento MUST tener asociados, en texto legible, el nombre
  de su categoría y su total con su moneda, sin depender del color ni de la interacción del
  mouse para identificarlo. El gráfico MUST cumplir el contraste AA de FR-048 y MUST NOT
  ser el único medio de acceso a los totales: los mismos números MUST estar disponibles en
  texto (derivado de AC-27 y FR-048).
- **FR-057**: Todo total, subtotal y balance MUST calcularse y mostrarse sin pérdida de
  precisión ni desborde aunque su valor exceda el límite de un movimiento individual
  (FR-017), dado que agrega hasta 10 000 movimientos. El límite de 13 dígitos enteros aplica
  al monto de un movimiento, no a los agregados (derivado de FR-017, FR-028 y del
  Principio V).
- **FR-042**: El dashboard y el resumen de la pantalla principal MUST mostrar únicamente las
  monedas con al menos un movimiento entre los que cumplen los filtros vigentes. Si ninguna
  moneda tiene movimientos, MUST mostrarse en cero todas las monedas del catálogo (AC-31).

#### Presentación e interfaz (US2, US3, US4)

- **FR-054**: Mientras el sistema espera datos del servidor, MUST indicarlo de forma
  visible en el listado y en el dashboard, distinguible tanto de un período sin resultados
  (FR-034) como de un error. Ante una falla de comunicación con el servidor —error técnico,
  no un rechazo de validación— MUST informarla como tal y MUST ofrecer reintentar, sin
  presentar el resultado como si fuera un período vacío (derivado de FR-034 y AC-31).
- **FR-063**: El campo de fecha MUST permitir tanto elegir de un calendario como escribir la
  fecha, y MUST usar el control de fecha nativo del navegador, de modo que el formato de
  entrada, la validación y el manejo por teclado sean los que la persona ya conoce (derivado
  de FR-016 y FR-048).
- **FR-064**: El listado MUST ofrecer una acción explícita para volver los filtros a sus
  valores por defecto —mes actual, todas las categorías, todas las monedas— disponible solo
  cuando algún filtro difiere de ellos (derivado de FR-024, FR-025 y FR-027).
- **FR-065**: El formulario de registro MUST ser usable en pantalla de teléfono, con los
  controles alcanzables y legibles sin desplazamiento horizontal. El listado MUST seguir
  siendo consultable en ese ancho. El dashboard MUST NOT degradarse a un estado roto, pero su
  diseño se optimiza para escritorio (derivado del Principio II: el registro de un gasto
  ocurre típicamente fuera del escritorio).
- **FR-058**: La interfaz y todos los mensajes del sistema, incluidos los motivos de
  rechazo, MUST estar en español.
- **FR-059**: El dashboard MUST presentar las categorías ordenadas por su total
  descendente y las monedas en un orden estable entre cargas. Un balance negativo —gastos
  mayores que ingresos— MUST mostrarse con su signo y distinguirse visualmente de uno
  positivo por algo más que el color (derivado de FR-028, FR-029 y FR-048).
- **FR-060**: Tras iniciar sesión el sistema MUST llevar a la pantalla principal, la del
  resumen del mes (FR-032). Desde cualquier pantalla MUST poder alcanzarse la pantalla
  principal, el listado, el dashboard, la gestión de categorías, el alta de un movimiento y
  la acción de cerrar sesión (derivado de AC-03, FR-005 y FR-032).
- **FR-061**: La nota de un movimiento MUST mostrarse como texto, sin interpretar su
  contenido como marcado ni como código, dado que es texto libre del usuario. Una nota que
  no entra en el ancho disponible MUST truncarse visualmente conservando el acceso a su
  contenido completo (derivado de FR-019 y del Principio I).

#### Seguridad y sesión (US1)

- **FR-035** *(RNF-03)*: El sistema MUST almacenar las contraseñas con hash seguro y MUST
  NOT guardarlas en texto plano ni con cifrado reversible.
- **FR-036** *(RNF-04)*: El sistema MUST expirar la sesión tras 24 h de inactividad.
  Cualquier operación autenticada del usuario renueva el plazo; la sesión vence cuando
  transcurren 24 h sin ninguna operación.
- **FR-037**: El sistema MUST exigir que la contraseña de alta tenga entre 8 y 128
  caracteres y MUST NOT imponer reglas de composición (mayúsculas, dígitos o símbolos
  obligatorios). Una contraseña fuera de ese rango MUST ser rechazada indicando el motivo,
  sin crear la cuenta (derivado de la aclaración de sesión 2026-08-14).
- **FR-043**: El rechazo de un intento de autenticación MUST indicar un motivo único que no
  permita distinguir si el email está registrado o si la contraseña es incorrecta.
- **FR-047** *(RNF-05)*: Tras 5 intentos de autenticación fallidos consecutivos sobre un
  mismo email, el sistema MUST rechazar todo intento nuevo sobre ese email durante al menos
  15 minutos, con el mismo motivo único de FR-043.
- **FR-053**: Cuando la sesión vence durante el envío de un formulario, el sistema MUST NOT
  ejecutar la acción y MUST conservar los datos ya tipeados, de modo que tras autenticarse
  nuevamente la persona pueda reintentar el guardado sin volver a cargarlos (derivado de
  AC-05, AC-36 y del Principio II).
- **FR-066**: El sistema MUST admitir varias sesiones simultáneas de una misma cuenta. Cada
  inicio de sesión crea una sesión independiente, y cerrar una MUST NOT invalidar a las demás
  (derivado de FR-005 y FR-036).
- **FR-055**: Fuera del entorno de desarrollo local, las credenciales y los datos
  financieros MUST viajar por un canal cifrado, y la credencial de sesión MUST marcarse de
  modo que el navegador no la envíe por un canal sin cifrar. En desarrollo local sobre
  `localhost` se admite el canal sin cifrar (derivado de FR-002, FR-035 y del Principio I).
- **FR-056**: El sistema MUST rechazar toda operación que cree, modifique o elimine datos
  cuando la petición no provenga de la propia aplicación, de modo que un sitio de terceros no
  pueda ejecutar acciones en nombre de una sesión abierta. El rechazo MUST ocurrir antes de
  tocar dato alguno (derivado de FR-003, FR-004 y del Principio I).
- **FR-048** *(RNF-06)*: El formulario de registro MUST poder completarse y enviarse
  íntegramente con el teclado; todo control interactivo MUST tener foco visible y una
  etiqueta asociada; el texto y los controles MUST cumplir contraste AA (4.5:1 en texto
  normal, 3:1 en texto grande y en componentes).

### Key Entities

- **Usuario**: la persona dueña de una cuenta. Atributos: email único —normalizado a
  minúsculas y sin espacios al borde—, credencial almacenada de forma no reversible. Es el propietario de sus categorías y movimientos, y
  la frontera de visibilidad de todos los datos.
- **Categoría**: etiqueta de clasificación de un movimiento. Atributos: nombre, tipo (gasto
  o ingreso), origen (predefinida del sistema o propia del usuario) y estado (activa o dada
  de baja). Las predefinidas son comunes a todos los usuarios y no se modifican; las propias
  pertenecen a un usuario. Una categoría dada de baja conserva su nombre en los movimientos
  que la usan.
- **Moneda**: unidad en la que se expresa un monto. Atributos: código ISO 4217
  (identificador único), nombre para mostrar (único y no ambiguo dentro del catálogo),
  cantidad de decimales admitidos e indicador de predeterminada (exactamente una). Es un catálogo administrado como dato, sin
  pantalla de gestión.
- **Movimiento**: un gasto o un ingreso registrado. Atributos: tipo (gasto o ingreso),
  monto, moneda, categoría, fecha y nota descriptiva opcional. Pertenece a un usuario, se
  expresa en una única moneda y solo agrega con movimientos de esa misma moneda.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001** *(RNF-01, AC-32)*: Con 1000 movimientos cargados, el percentil 95 del tiempo
  hasta ver los datos del dashboard es menor a 2 segundos, medido sobre 100 ejecuciones.
- **SC-002** *(RNF-01, AC-33)*: Con 10000 movimientos cargados, el percentil 95 del tiempo
  hasta ver los datos del dashboard es menor a 4 segundos, medido sobre 100 ejecuciones.
- **SC-003** *(RNF-02, AC-34)*: El percentil 95 del tiempo entre confirmar el formulario de
  registro y ver el movimiento confirmado es menor a 1 segundo, medido sobre 100
  ejecuciones.
- **SC-004**: Registrar un gasto típico requiere completar un solo campo (el monto) y elegir
  una categoría: fecha y moneda ya vienen con un valor válido por defecto.
- **SC-005** *(AC-06, AC-07, AC-08)*: En 100 % de los intentos de acceder a datos de otra
  cuenta —por navegación o indicando el identificador del recurso directamente— el sistema
  deniega la operación y el dato ajeno queda sin cambios.
- **SC-006** *(RNF-03, AC-35)*: 0 contraseñas recuperables desde los datos almacenados.
- **SC-007** *(RF-29, AC-41, AC-42, AC-43)*: 100 % de los totales, subtotales y balances
  mostrados corresponden a una única moneda identificada; ninguno suma montos de monedas
  distintas.
- **SC-008** *(RF-32, AC-49)*: Incorporar una moneda nueva al catálogo y poder registrar un
  movimiento con ella no requiere ningún cambio de código.
- **SC-009** *(AC-31)*: Una cuenta sin movimientos en el período filtrado ve ceros y un
  gráfico sin datos, con 0 mensajes de error.
- **SC-010** *(RNF-04, AC-36)*: Tras 24 h de inactividad, 100 % de los intentos de acceso
  exigen autenticarse nuevamente.

## Assumptions

Los siguientes puntos provienen de la sección "Supuestos abiertos" del PRD y de decisiones
razonables tomadas para que los requerimientos fueran verificables. Conviene confirmarlos
antes de implementar, pero ninguno bloquea la planificación.

- Las categorías tienen tipo (gasto o ingreso) y el formulario solo ofrece las del tipo que
  se está cargando.
- Catálogo predefinido: gastos → Comida, Transporte, Vivienda, Servicios, Salud, Ocio,
  Otros; ingresos → Sueldo, Ingreso extra, Otros.
- Las categorías son compartidas entre monedas: la misma categoría se usa se gaste en la
  moneda que sea, y el dashboard la abre por moneda al totalizar. La alternativa (una
  categoría por moneda) duplicaría el catálogo predefinido.
- La cantidad de decimales admitidos es un dato de cada moneda, no una constante: pesos y
  dólares usan dos, pero una moneda sin centavos usaría cero.
- El nombre de una categoría propia es único dentro de un mismo usuario y tipo; usuarios
  distintos pueden repetir nombres entre sí.
- Un rango de fechas con la fecha inicial posterior a la final se rechaza con un mensaje, en
  lugar de devolver un listado vacío.
- Una nota compuesta solo de espacios equivale a una nota vacía.
- Los filtros del listado y los del dashboard son independientes entre sí; ajustar uno no
  modifica el otro.
- El acceso es por navegador, con una persona por cuenta y sin uso concurrente relevante.

### Fuera de alcance

Tomado literalmente de la sección "Fuera de Alcance" del PRD; es vinculante según el
Principio III de la constitución.

- Cuentas o gastos compartidos y visibilidad de movimientos de otro usuario (sí entran
  varias cuentas aisladas entre sí).
- Conexión con bancos o tarjetas.
- Notificaciones push o recordatorios.
- Exportación a otros formatos (PDF, Excel).
- Presupuestos y alertas de tope.
- Entrada de datos por voz o imagen, y registro por texto libre con extracción por IA.
- Recuperación de contraseña olvidada y cambio de contraseña.
- Modificación o eliminación de las categorías predefinidas del sistema.
- Movimientos recurrentes o programados.
- Conversión de divisas: sin cotización, sin total consolidado, sin balance único.
- Alta, edición y baja de monedas desde la interfaz.
- Adjuntar comprobantes o archivos a un movimiento.
- Buscar, filtrar, agrupar o totalizar por la nota del movimiento.
- Etiquetas reutilizables como segunda dimensión de clasificación.

### Exclusiones adicionales de esta spec

No provienen del PRD: son decisiones tomadas al revisar los checklists de calidad
(`checklists/security.md`, `money.md`, `ux.md`) el 2026-08-15. Se registran para que consten
como decisión consciente y no como omisión. Incorporar cualquiera de ellas requiere enmendar
el PRD primero, según el Principio III de la constitución.

- Verificación del email en el alta.
- Vencimiento absoluto de sesión, independiente de la actividad (rige solo RNF-04).
- Registro de eventos de seguridad y auditoría.
- Baja de cuenta y eliminación de los datos del usuario.
- Deshacer una eliminación.
- Subtotales dentro del listado de movimientos.
- Agrupar las categorías menores del dashboard en un "otros".
- Quitar o desactivar monedas del catálogo.
- Cambiar la cantidad de decimales de una moneda que ya tiene movimientos registrados.

### Nota de trazabilidad sobre FR-055 y FR-056

FR-055 (canal cifrado) y FR-056 (rechazo de peticiones de terceros) son los dos únicos
requerimientos de esta spec que **no** trazan a un RF o RNF del PRD. Se derivan del
Principio I de la constitución: una operación que un tercero fuerza sobre la sesión de un
usuario, o una credencial que viaja legible por la red, violan el aislamiento y la
privacidad de la cuenta con la misma consecuencia irreversible que un bug de filtrado. Se
los trata como propiedades de seguridad de FR-003 y FR-004, no como funcionalidad nueva: no
agregan ninguna pantalla, ningún dato ni ninguna acción del usuario.

Queda registrado acá como decisión consciente. Si se los considerara alcance nuevo, el
camino correcto según el Principio III sería enmendar el PRD con un RNF antes de
implementarlos.

## Dependencies

- Base de datos disponible para persistir usuarios, categorías, monedas y movimientos.
- Mecanismo de hashing de contraseñas de fortaleza reconocida (bcrypt o argon2) para
  cumplir FR-035.

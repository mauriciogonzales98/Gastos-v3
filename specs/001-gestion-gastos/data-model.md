# Fase 1 — Modelo de datos: Gestión de Gastos Personales

**Feature**: `001-gestion-gastos` | **Fecha**: 2026-08-15 | **Plan**: [plan.md](./plan.md)

Deriva de "Key Entities" de la [spec](./spec.md) y de las decisiones de
[research.md](./research.md). Motor: MySQL 8.4.5, schema `gestiongastos`, `utf8mb4`.
Colación por defecto `utf8mb4_0900_ai_ci` (insensible a mayúsculas), salvo donde se indica.

---

## Diagrama de relaciones

```text
Usuario 1 ──< Sesion
   │
   ├──< Categoria (UsuarioId NULL = predefinida del sistema, compartida)
   │
   └──< Movimiento >── Categoria
                  └─── Moneda
```

---

## Usuario

Dueño de una cuenta y frontera de visibilidad de todos los datos (Principio I).

| Campo | Tipo | Restricciones | Origen |
|---|---|---|---|
| `Id` | `BIGINT` | PK, autoincremental | — |
| `Email` | `VARCHAR(254)` | NOT NULL, único, colación `utf8mb4_0900_as_cs` | FR-001, FR-040 |
| `HashContrasena` | `VARCHAR(255)` | NOT NULL — Argon2id codificado con sus parámetros | FR-035, D-02 |
| `IntentosFallidos` | `INT` | NOT NULL, default 0 | FR-047, D-03 |
| `BloqueadoHasta` | `DATETIME(6)` NULL | UTC; NULL = sin bloqueo | FR-047 |
| `CreadoEn` | `DATETIME(6)` | NOT NULL, UTC | — |

**Reglas de validación**

- `Email` con formato de dirección válida y ≤ 254 caracteres (FR-001).
- `Email` se normaliza **antes** de guardar y de comparar: `Trim()` y minúsculas
  invariantes (FR-040). Como la normalización garantiza que solo se almacenan minúsculas,
  la columna usa colación sensible a mayúsculas; la insensibilidad de FR-040 la aporta la
  normalización, no la base. Así `A@x.com` y `a@x.com` colisionan en el índice único porque
  ambos se guardan como `a@x.com`.
- Contraseña de entre 8 y 128 caracteres, sin reglas de composición (FR-037). **No** se
  normaliza (FR-040).
- La contraseña nunca se persiste ni se registra en texto plano (FR-035, SC-006).

**Índices**: `UQ_Usuarios_Email (Email)`.

---

## Sesion

Sesión activa, respaldo del `ITicketStore` (D-01). Existe para que cerrar sesión invalide
del lado del servidor (FR-005) y para la expiración deslizante de 24 h (FR-036).

| Campo | Tipo | Restricciones | Origen |
|---|---|---|---|
| `Id` | `CHAR(36)` | PK, identificador opaco generado por el servidor | FR-003 |
| `UsuarioId` | `BIGINT` | NOT NULL, FK → `Usuario.Id`, ON DELETE CASCADE | FR-004 |
| `Ticket` | `VARBINARY(2048)` | NOT NULL — ticket serializado | D-01 |
| `ExpiraEn` | `DATETIME(6)` | NOT NULL, UTC | FR-036 |
| `UltimoAccesoEn` | `DATETIME(6)` | NOT NULL, UTC | FR-036 |

**Reglas**

- Cada operación autenticada renueva `ExpiraEn = ahora + 24 h` (FR-036, AC-36).
- `POST /api/auth/logout` **elimina** la fila; la cookie del cliente deja de resolver
  aunque se conserve (FR-005, AC-09).
- Una sesión con `ExpiraEn` pasado se trata como inexistente y se purga.

**Índices**: `IX_Sesiones_UsuarioId`, `IX_Sesiones_ExpiraEn` (purga).

---

## Moneda

Catálogo administrado como dato, sin pantalla de gestión (FR-011, FR-012, D-09).

| Campo | Tipo | Restricciones | Origen |
|---|---|---|---|
| `Codigo` | `CHAR(3)` | PK — ISO 4217 | FR-011 |
| `NombreParaMostrar` | `VARCHAR(60)` | NOT NULL, único | FR-011, FR-026 |
| `Decimales` | `TINYINT` | NOT NULL, 0–4 | FR-011, FR-017 |
| `EsPredeterminada` | `BOOLEAN` | NOT NULL, default `false` | FR-011, FR-014 |

**Reglas**

- Exactamente una fila con `EsPredeterminada = true` (FR-011, AC-48). Se garantiza con una
  columna generada `PredeterminadaUnica` = `IF(EsPredeterminada, 1, NULL)` bajo índice
  único: MySQL no soporta índices únicos filtrados.
- `Decimales` es el único origen de la precisión admitida de un monto (FR-017, Principio V).
- Sumar una fila alcanza para que la moneda aparezca en el formulario y se pueda usar, sin
  tocar código (SC-008, AC-49).
- Quitar monedas o cambiar los decimales de una que ya tiene movimientos está fuera de
  alcance.

**Datos iniciales**

| Codigo | NombreParaMostrar | Decimales | EsPredeterminada |
|---|---|---|---|
| `ARS` | Peso argentino | 2 | `true` |
| `USD` | Dólar estadounidense | 2 | `false` |

Los nombres son únicos y no ambiguos, como exige FR-011.

---

## Categoria

Etiqueta de clasificación. Una sola tabla para predefinidas y propias (D-10).

| Campo | Tipo | Restricciones | Origen |
|---|---|---|---|
| `Id` | `BIGINT` | PK, autoincremental | — |
| `UsuarioId` | `BIGINT` NULL | FK → `Usuario.Id`; **NULL = predefinida del sistema** | FR-006, FR-007 |
| `Nombre` | `VARCHAR(60)` | NOT NULL | FR-007 |
| `Tipo` | `TINYINT` | NOT NULL — 1 = gasto, 2 = ingreso | FR-006, FR-044 |
| `Activa` | `BOOLEAN` | NOT NULL, default `true` | FR-009 |

**Reglas de validación**

- `Nombre` no vacío tras `Trim()`, ≤ 60 caracteres.
- Único por `(UsuarioId, Tipo, Nombre)` entre las propias: dos usuarios distintos sí pueden
  repetir un nombre (supuesto de la spec).
- `UsuarioId IS NULL` → predefinida: **no** se puede modificar ni eliminar; el intento se
  rechaza y la fila queda intacta (FR-006, AC-11).
- Baja = `Activa = false`, nunca `DELETE` (FR-009). La fila persiste, así que los
  movimientos que la referencian siguen mostrando su nombre y sumando en el dashboard
  (AC-14).
- El selector del formulario y los filtros ofrecen solo `Activa = true` del tipo en curso
  (FR-010, AC-10).
- Renombrar afecta a los movimientos ya registrados por referencia, no por copia (AC-13).

**Visibilidad**: `UsuarioId IS NULL OR UsuarioId = <usuario de la sesión>`. Las mutaciones
exigen además `UsuarioId = <usuario de la sesión>` (AC-11 y aislamiento de categorías
propias, escenario 8 de US1).

**Índices**: `UQ_Categorias_Usuario_Tipo_Nombre (UsuarioId, Tipo, Nombre)`,
`IX_Categorias_Usuario_Tipo_Activa (UsuarioId, Tipo, Activa)`.

**Datos iniciales** (`UsuarioId = NULL`, `Activa = true`), tomados del supuesto de la spec:

- Gasto: Comida, Transporte, Vivienda, Servicios, Salud, Ocio, Otros.
- Ingreso: Sueldo, Ingreso extra, Otros.

> "Otros" existe en ambos tipos: el índice único los distingue por `Tipo`.

---

## Movimiento

Un gasto o un ingreso registrado. Pertenece a un usuario y se expresa en una única moneda.

| Campo | Tipo | Restricciones | Origen |
|---|---|---|---|
| `Id` | `BIGINT` | PK, autoincremental — también es el desempate del orden | FR-041 |
| `UsuarioId` | `BIGINT` | NOT NULL, FK → `Usuario.Id`, ON DELETE CASCADE | FR-004 |
| `Tipo` | `TINYINT` | NOT NULL — 1 = gasto, 2 = ingreso; **inmutable** | FR-044 |
| `Monto` | `DECIMAL(17,4)` | NOT NULL, > 0 | FR-017, D-06 |
| `MonedaCodigo` | `CHAR(3)` | NOT NULL, FK → `Moneda.Codigo` | FR-013 |
| `CategoriaId` | `BIGINT` | NOT NULL, FK → `Categoria.Id` | FR-018 |
| `Fecha` | `DATE` | NOT NULL — fecha de calendario, sin hora ni zona | FR-039 |
| `Nota` | `VARCHAR(120)` NULL | ≤ 120 caracteres | FR-019 |
| `CreadoEn` | `DATETIME(6)` | NOT NULL, UTC | — |
| `ActualizadoEn` | `DATETIME(6)` | NOT NULL, UTC | — |

**Reglas de validación**

- `Monto` > 0, con a lo sumo `Moneda.Decimales` decimales y ≤ 13 dígitos enteros
  (FR-017, AC-18). Se valida contra la fila de la moneda **elegida**, no contra una
  constante.
- `MonedaCodigo` debe existir en el catálogo; si no, se rechaza (FR-013, AC-39). Ausente
  → moneda predeterminada (FR-014, AC-38).
- `CategoriaId` obligatorio (FR-018, AC-40), visible para el usuario y de **igual `Tipo`**
  que el movimiento (FR-044, AC-10). `Activa = true` se exige al **crear** y al **cambiar**
  la categoría; un movimiento que conserva su categoría actual la mantiene aunque esté dada
  de baja (FR-049).
- `Fecha` ausente → hoy en la zona local del usuario (FR-016, AC-17). Fecha posterior a ese
  "hoy" → rechazo (FR-045).
- `Nota`: se aplica `Trim()`; si queda vacía se guarda `NULL` (AC-51). Más de 120
  caracteres → rechazo (AC-52).
- `Tipo` no se puede modificar después de registrado (FR-044); `PUT` solo admite monto,
  moneda, categoría, fecha y nota (FR-020).
- `UsuarioId` se asigna desde la sesión y se ignora cualquier valor que llegue del cliente
  (FR-004, AC-08).
- Todo rechazo indica el motivo y no crea ni modifica nada (FR-022).

**Índices**

- `IX_Movimientos_Listado (UsuarioId, Fecha DESC, Id DESC)` — orden y paginación
  (FR-041, D-07).
- `IX_Movimientos_Dashboard (UsuarioId, Fecha, MonedaCodigo, Tipo)` — agregaciones
  (FR-028, FR-029, D-08).
- `IX_Movimientos_CategoriaId (CategoriaId)` — soporte de la FK y del filtro por categoría.

---

## Enumeración: TipoMovimiento

| Valor | Nombre | Uso |
|---|---|---|
| 1 | `Gasto` | valor por defecto del formulario (FR-044) |
| 2 | `Ingreso` | — |

Se persiste como `TINYINT` y comparte semántica entre `Movimiento.Tipo` y `Categoria.Tipo`;
esa igualdad es la que sostiene la regla "la categoría es siempre del mismo tipo que el
movimiento".

---

## Vistas de agregación (no son tablas)

Resultados calculados en SQL, nunca en el cliente (Principio V, D-08).

**Gastos por categoría y moneda** (FR-028) — filtra `Tipo = Gasto`, el rango de fechas y,
si se indicó, la moneda; agrupa por `(CategoriaId, MonedaCodigo)` y suma `Monto`. Devuelve
el nombre de la categoría aunque esté dada de baja (AC-14).

**Balance por moneda** (FR-029) — agrupa por `(MonedaCodigo, Tipo)` sobre el rango
filtrado; el balance de cada moneda es su suma de ingresos menos su suma de gastos. Nunca
se suman montos de monedas distintas (FR-033, SC-007).

**Resumen del mes actual** (FR-032) — igual al balance, con el rango fijado al mes en curso
en la zona local del usuario (FR-039), devolviendo total ingresado y total gastado por
moneda.

**Precisión del agregado** (FR-057) — el límite de 13 dígitos enteros de `DECIMAL(17,4)`
acota el monto de **un movimiento**, no la suma de hasta 10 000 de ellos, que puede alcanzar
17 dígitos enteros. `SUM()` sobre `DECIMAL` en MySQL ensancha la precisión del resultado, y
`decimal` de C# admite 28-29 dígitos significativos, así que la cadena no trunca en ningún
tramo; T131 lo verifica en el extremo superior. Ningún agregado se materializa en una columna
`DECIMAL(17,4)`.

En las tres: si ninguna moneda tiene movimientos en el período, se devuelven **todas** las
del catálogo en cero; si alguna tiene, se devuelven solo las que tienen (FR-042, FR-034,
AC-31). Los totales se calculan sobre todos los movimientos que cumplen el filtro, con
independencia de la paginación del listado (FR-033).

---

## Trazabilidad entidad → requerimientos

| Entidad | FR cubiertos | Historias |
|---|---|---|
| `Usuario` | FR-001, FR-002, FR-035, FR-037, FR-040, FR-043, FR-047 | US1 |
| `Sesion` | FR-003, FR-004, FR-005, FR-036 | US1 |
| `Moneda` | FR-011, FR-012, FR-013, FR-014, FR-026, FR-027, FR-031 | US2, US3, US4 |
| `Categoria` | FR-006 a FR-010, FR-024 | US2, US3, US5 |
| `Movimiento` | FR-015 a FR-023, FR-025, FR-038, FR-039, FR-041, FR-044, FR-045, FR-046 | US2, US3 |
| Vistas de agregación | FR-028 a FR-034, FR-042 | US4 |

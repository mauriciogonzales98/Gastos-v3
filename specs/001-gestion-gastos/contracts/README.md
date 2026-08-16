# Contratos — `001-gestion-gastos`

## Contenido

- [`openapi.yaml`](./openapi.yaml) — contrato completo de la API REST: 13 rutas, 18
  operaciones, 16 esquemas. Es la interfaz que el frontend consume y la que los tests de contrato
  verifican.

## Invariantes del contrato

Estas cinco reglas valen para toda la superficie y no se repiten endpoint por endpoint:

1. **El propietario nunca viaja en el request.** Ningún esquema de entrada tiene
   `usuarioId`; el servidor lo toma de la sesión activa. Un cliente que lo mande igual no
   cambia nada (FR-004, AC-08).
2. **Recurso ajeno = recurso inexistente.** `GET`, `PUT` y `DELETE` sobre un identificador
   de otro usuario devuelven exactamente el mismo `404` que uno que no existe, y el recurso
   ajeno queda intacto (FR-004, AC-07).
3. **Sesión obligatoria.** Todo salvo `/api/auth/registro`, `/api/auth/login`, `/health` y
   `/health/db` exige la cookie `gg_sesion`. Sin ella, o vencida por 24 h de inactividad,
   `401` y la acción no se ejecuta (FR-003, FR-036, AC-05, AC-36).
4. **Una moneda por total.** Todo campo de total, subtotal o balance viene acompañado de su
   `monedaCodigo`. No existe en el contrato ningún campo de total consolidado, porque no
   existe la conversión (FR-033, SC-007).
5. **La petición viene de la propia aplicación.** Las 9 operaciones que crean, modifican o
   eliminan —`registro` y `login` incluidos— verifican el origen y devuelven `403` antes de
   tocar dato alguno si no coincide. Incluir `login` cierra el *login CSRF*, donde un tercero
   fuerza a la víctima a autenticarse con la cuenta del atacante (FR-056, D-12).

## Decisiones de representación

- **Montos como string.** `"1234.56"`, no `1234.56`. Un `number` de JSON es un IEEE-754 de
  doble precisión, y el Principio V prohíbe que un monto pase por punto flotante en ningún
  tramo. El patrón `^\d{1,13}(\.\d{1,4})?$` refleja el límite de 13 dígitos enteros de
  FR-017; los decimales admitidos en cada caso los define `Moneda.decimales`, no el patrón.
- **Fechas como `YYYY-MM-DD`.** Sin hora ni offset: es una fecha de calendario (FR-039).
- **`X-Client-Timezone`.** Header opcional con el identificador IANA del navegador, con el
  que el servidor resuelve "hoy" y los límites del mes en la zona del usuario en vez de en
  la suya (FR-039, D-05 de `research.md`). Ausente o irresoluble, cae a UTC.
- **Errores en `application/problem+json`** (RFC 9457), con `detail` mostrable al usuario,
  porque FR-022 exige que todo rechazo indique su motivo.
- **`401` uniforme en login.** Email no registrado, contraseña incorrecta y cuenta
  bloqueada devuelven el mismo cuerpo: distinguirlos permitiría enumerar cuentas
  (FR-043, FR-047).

## Cobertura de requerimientos

| Grupo de endpoints | FR |
|---|---|
| `/api/auth/*` | FR-001 a FR-005, FR-035 a FR-037, FR-040, FR-043, FR-047 |
| `/api/monedas` | FR-011, FR-012, FR-014, FR-026 |
| `/api/categorias*` | FR-006 a FR-010, FR-046 |
| `/api/movimientos*` | FR-013, FR-015 a FR-027, FR-038, FR-039, FR-041, FR-044, FR-045, FR-046 |
| `/api/dashboard`, `/api/resumen` | FR-028 a FR-034, FR-042 |
| `/health`, `/health/db` | smoke checks exigidos por la constitución |
| Toda la superficie | FR-055 (cookie `Secure` fuera de desarrollo), FR-056 (`403` por origen) |

Sin contrapartida en la API, por ser contratos de interfaz verificados en el frontend:
FR-048 (teclado, foco visible, contraste AA), FR-050 (gráfico legible), FR-051 (formato de
salida del monto), FR-052 (confirmación y reinicio del formulario), FR-053 (datos
conservados al vencer la sesión), FR-054 (estados de carga y fallas), FR-058 (idioma),
FR-059 (orden y balance negativo), FR-060 (navegación) y FR-061 (nota como texto).

FR-049 (editar un movimiento con categoría dada de baja) sí está en el contrato: lo documenta
la descripción de `PUT /api/movimientos/{id}`.

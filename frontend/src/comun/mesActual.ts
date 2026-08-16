/**
 * Primer y último día del mes actual en la zona local del usuario (FR-039).
 *
 * Se calcula acá y no en el servidor porque los filtros arrancan visibles: mostrar el
 * período que se está viendo es lo que evita la duda de "¿qué estoy mirando?" cuando el
 * listado ya viene filtrado. El servidor resuelve el mismo mes si no le mandan fechas, así
 * que el resultado no cambia; lo que cambia es que ahora se ve.
 */
export function mesActual(): { desde: string; hasta: string } {
  const hoy = new Date();
  const anio = hoy.getFullYear();
  const mes = hoy.getMonth();
  const aIso = (d: Date) =>
    `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;

  return {
    desde: aIso(new Date(anio, mes, 1)),
    // Día 0 del mes siguiente es el último del actual, sin tabla de días por mes.
    hasta: aIso(new Date(anio, mes + 1, 0)),
  };
}

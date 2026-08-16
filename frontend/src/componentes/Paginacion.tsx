/**
 * Navegación entre páginas conservando los filtros vigentes, con el total de coincidencias
 * del conjunto filtrado, no de la página (FR-038).
 */
export default function Paginacion({
  pagina,
  tamanoPagina,
  total,
  alCambiar,
}: {
  pagina: number;
  tamanoPagina: number;
  total: number;
  alCambiar: (pagina: number) => void;
}) {
  const ultima = Math.max(1, Math.ceil(total / tamanoPagina));
  const desde = total === 0 ? 0 : (pagina - 1) * tamanoPagina + 1;
  const hasta = Math.min(pagina * tamanoPagina, total);

  return (
    <nav aria-label="Paginación" className="paginacion">
      <span aria-live="polite" className="paginacion__estado">
        {total === 0
          ? 'Sin movimientos'
          : `${desde}–${hasta} de ${total} movimiento${total === 1 ? '' : 's'}`}
      </span>
      <button
        type="button"
        className="boton--chico"
        onClick={() => alCambiar(pagina - 1)}
        disabled={pagina <= 1}
      >
        Anterior
      </button>
      <button
        type="button"
        className="boton--chico"
        onClick={() => alCambiar(pagina + 1)}
        disabled={pagina >= ultima}
      >
        Siguiente
      </button>
    </nav>
  );
}

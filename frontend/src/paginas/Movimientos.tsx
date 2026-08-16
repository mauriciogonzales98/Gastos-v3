import { useState } from 'react';
import { Link } from 'react-router';
import { useMonedas, useCategorias } from '../api/catalogos';
import { useMovimientos, useEliminarMovimiento, type Filtros } from '../api/movimientos';
import { formatearMonto, formatearConMoneda } from '../comun/formatoDeMonto';
import { mesActual } from '../comun/mesActual';
import ConfirmarEliminacion from '../componentes/ConfirmarEliminacion';
import Paginacion from '../componentes/Paginacion';

/** "2026-08-16" → "16/08/2026", sin construir un Date para no correr la zona horaria. */
function fechaCorta(iso: string): string {
  const [anio, mes, dia] = iso.split('-');
  return `${dia}/${mes}/${anio}`;
}

/**
 * Filtros por defecto: mes actual, todas las categorías, todas las monedas (FR-025, AC-25).
 * Las fechas vienen visibles en vez de vacías: el listado ya sale filtrado por el mes, y
 * dejar los campos en blanco escondía cuál era el período mostrado.
 */
const filtrosIniciales = (): Filtros => ({ ...mesActual(), pagina: 1 });

export default function Movimientos() {
  const [filtros, setFiltros] = useState<Filtros>(filtrosIniciales);
  const [aEliminar, setAEliminar] = useState<number | null>(null);

  const monedas = useMonedas();
  // El filtro de categoría ofrece las de ambos tipos, porque el listado no distingue.
  const gastos = useCategorias('gasto');
  const ingresos = useCategorias('ingreso');
  const movimientos = useMovimientos(filtros);
  const eliminar = useEliminarMovimiento();

  const categorias = [...(gastos.data ?? []), ...(ingresos.data ?? [])];

  /** Cambiar cualquier filtro vuelve a la primera página del resultado nuevo (FR-038). */
  function cambiarFiltro(cambio: Partial<Filtros>) {
    setFiltros((previos) => ({ ...previos, ...cambio, pagina: 1 }));
  }

  // "Limpiar filtros" aparece solo si algo difiere del estado por defecto (FR-064). Con las
  // fechas precargadas, el mes actual ya no cuenta como filtro puesto.
  const porDefecto = filtrosIniciales();
  const hayFiltros =
    filtros.desde !== porDefecto.desde ||
    filtros.hasta !== porDefecto.hasta ||
    filtros.categoriaId !== undefined ||
    filtros.monedaCodigo !== undefined;

  const movimientoAEliminar = movimientos.data?.items.find((m) => m.id === aEliminar);

  return (
    <>
      <div className="acciones" style={{ justifyContent: 'space-between' }}>
        <h1>Movimientos</h1>
        {/* El alta vive en Principal; desde acá se llega en un clic. */}
        <Link to="/" className="boton--enlace">
          Registrar movimiento
        </Link>
      </div>

      <form className="filtros" aria-label="Filtros" onSubmit={(e) => e.preventDefault()}>
        <label>
          Desde{' '}
          <input
            type="date"
            value={filtros.desde ?? ''}
            onChange={(e) => cambiarFiltro({ desde: e.target.value || undefined })}
          />
        </label>{' '}
        <label>
          Hasta{' '}
          <input
            type="date"
            value={filtros.hasta ?? ''}
            onChange={(e) => cambiarFiltro({ hasta: e.target.value || undefined })}
          />
        </label>{' '}
        <label>
          Categoría{' '}
          <select
            value={filtros.categoriaId ?? ''}
            onChange={(e) =>
              cambiarFiltro({ categoriaId: e.target.value ? Number(e.target.value) : undefined })
            }
          >
            <option value="">Todas las categorías</option>
            {categorias.map((c) => (
              <option key={c.id} value={c.id}>
                {c.nombre}
              </option>
            ))}
          </select>
        </label>{' '}
        <label>
          Moneda{' '}
          <select
            value={filtros.monedaCodigo ?? ''}
            onChange={(e) => cambiarFiltro({ monedaCodigo: e.target.value || undefined })}
          >
            <option value="">Todas las monedas</option>
            {(monedas.data ?? []).map((m) => (
              <option key={m.codigo} value={m.codigo}>
                {m.nombreParaMostrar}
              </option>
            ))}
          </select>
        </label>{' '}
        {/* FR-064: solo aparece cuando hay algo que limpiar. */}
        {hayFiltros && (
          <button type="button" className="boton--chico" onClick={() => setFiltros(filtrosIniciales())}>
            Limpiar filtros
          </button>
        )}
      </form>

      {movimientoAEliminar && (
        <ConfirmarEliminacion
          descripcion={`el movimiento de ${formatearConMoneda(movimientoAEliminar.monto, movimientoAEliminar.moneda)} en ${movimientoAEliminar.categoria.nombre}`}
          enCurso={eliminar.isPending}
          alCancelar={() => setAEliminar(null)}
          alConfirmar={() =>
            eliminar.mutate(movimientoAEliminar.id, { onSuccess: () => setAEliminar(null) })
          }
        />
      )}

      {movimientos.isPending && <p aria-live="polite">Cargando movimientos…</p>}

      {movimientos.isError && (
        <div role="alert">
          <p>No se pudieron cargar los movimientos: {movimientos.error.message}</p>
          <button type="button" onClick={() => movimientos.refetch()}>
            Reintentar
          </button>
        </div>
      )}

      {movimientos.data && (
        <>
          <div className="tabla-desplazable">
          <table>
            <caption>Movimientos del período filtrado</caption>
            <thead>
              <tr>
                <th scope="col">Fecha</th>
                <th scope="col">Tipo</th>
                <th scope="col">Categoría</th>
                <th scope="col" className="monto">Monto</th>
                <th scope="col">Moneda</th>
                <th scope="col">Nota</th>
                <th scope="col">Acciones</th>
              </tr>
            </thead>
            <tbody>
              {movimientos.data.items.map((m) => (
                <tr key={m.id}>
                  <td>{fechaCorta(m.fecha)}</td>
                  <td>{m.tipo === 'gasto' ? 'Gasto' : 'Ingreso'}</td>
                  <td>{m.categoria.nombre}</td>
                  {/* El monto siempre acompañado de su moneda (FR-051, AC-44). */}
                  {/*
                    Monto y moneda en columnas separadas: repetir "Peso argentino" en cada
                    fila satura una tabla densa. FR-026 exige el nombre para mostrar, y la
                    columna propia lo conserva sin repetirlo dentro de la cifra.
                  */}
                  <td className="monto">{formatearMonto(m.monto, m.moneda.decimales)}</td>
                  <td>{m.moneda.nombreParaMostrar}</td>
                  {/* Texto plano y truncado, sin interpretar marcado (FR-061). */}
                  <td
                    title={m.nota ?? undefined}
                    style={{
                      maxWidth: '20ch',
                      overflow: 'hidden',
                      textOverflow: 'ellipsis',
                      whiteSpace: 'nowrap',
                    }}
                  >
                    {m.nota}
                  </td>
                  <td>
                    <Link
                      to={`/movimientos/${m.id}/editar`}
                      className="boton--enlace boton--chico"
                    >
                      Editar
                    </Link>{' '}
                    <button
                      type="button"
                      className="boton--chico"
                      onClick={() => setAEliminar(m.id)}
                    >
                      Eliminar
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
          </div>

          {movimientos.data.total === 0 && <p>No hay movimientos en el período filtrado.</p>}

          <Paginacion
            pagina={movimientos.data.pagina}
            tamanoPagina={movimientos.data.tamanoPagina}
            total={movimientos.data.total}
            alCambiar={(pagina) => setFiltros((previos) => ({ ...previos, pagina }))}
          />
        </>
      )}
    </>
  );
}

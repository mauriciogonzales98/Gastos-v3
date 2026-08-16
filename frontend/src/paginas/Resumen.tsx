import { useState } from 'react';
import { PieChart, Pie, Cell, ResponsiveContainer, Legend } from 'recharts';
import { useMonedas, type Moneda } from '../api/catalogos';
import { useDashboard, type FiltrosDashboard, type TotalPorCategoria } from '../api/dashboard';
import { formatearMonto } from '../comun/formatoDeMonto';
import { mesActual } from '../comun/mesActual';

/**
 * Pantalla "Resumen": gastos por categoría y balance por moneda, con filtros propios,
 * independientes de los del listado.
 *
 * En el código el nombre sigue siendo "dashboard" —el endpoint, la clave de caché y los
 * hooks— para no confundirlo con `/api/resumen`, que devuelve los totales del mes actual y
 * alimenta la pantalla Principal. Son dos cosas distintas con nombres parecidos.
 */

/**
 * Paleta del gráfico, pensada para fondo oscuro: cada color supera 3:1 contra el panel, que
 * es lo que WCAG pide para objetos gráficos.
 *
 * El color **no** es el único medio de identificar una categoría: cada porción tiene su
 * nombre y su total en texto, en la tabla de al lado (FR-050, FR-059).
 */
const COLORES = ['#7aa2ff', '#6ee7a8', '#ffb86b', '#c792ea', '#ff8a80', '#5ad1e6', '#f2d16b'];

export default function Resumen() {
  // Mismo criterio que el listado: el período se ve, en vez de estar implícito.
  // Los filtros del Resumen son independientes de los del listado (supuesto de la spec).
  const [filtros, setFiltros] = useState<FiltrosDashboard>(mesActual);
  const monedas = useMonedas();
  const dashboard = useDashboard(filtros);

  const porMoneda = (codigo: string): Moneda | undefined =>
    monedas.data?.find((m) => m.codigo === codigo);

  /** El gráfico es de una sola moneda por vez: una torta con dos no significa nada. */
  const monedaDelGrafico =
    filtros.monedaCodigo ?? dashboard.data?.gastosPorCategoria[0]?.monedaCodigo;

  const delGrafico: TotalPorCategoria[] =
    dashboard.data?.gastosPorCategoria.filter((g) => g.monedaCodigo === monedaDelGrafico) ?? [];

  return (
    <>
      <h1>Resumen</h1>

      <form className="filtros" aria-label="Filtros del dashboard" onSubmit={(e) => e.preventDefault()}>
        <label>
          Desde{' '}
          <input
            type="date"
            value={filtros.desde ?? ''}
            onChange={(e) => setFiltros((f) => ({ ...f, desde: e.target.value || undefined }))}
          />
        </label>{' '}
        <label>
          Hasta{' '}
          <input
            type="date"
            value={filtros.hasta ?? ''}
            onChange={(e) => setFiltros((f) => ({ ...f, hasta: e.target.value || undefined }))}
          />
        </label>{' '}
        <label>
          Moneda{' '}
          <select
            value={filtros.monedaCodigo ?? ''}
            onChange={(e) =>
              setFiltros((f) => ({ ...f, monedaCodigo: e.target.value || undefined }))
            }
          >
            <option value="">Todas las monedas</option>
            {(monedas.data ?? []).map((m) => (
              <option key={m.codigo} value={m.codigo}>
                {m.nombreParaMostrar}
              </option>
            ))}
          </select>
        </label>
      </form>

      {dashboard.isPending && <p aria-live="polite">Cargando totales…</p>}

      {dashboard.isError && (
        <div role="alert">
          <p>No se pudieron cargar los totales: {dashboard.error.message}</p>
          <button type="button" onClick={() => dashboard.refetch()}>
            Reintentar
          </button>
        </div>
      )}

      {dashboard.data && (
        <>
          <section aria-labelledby="titulo-gastos">
            <h2 id="titulo-gastos">Gastos por categoría</h2>

            {dashboard.data.gastosPorCategoria.length === 0 ? (
              // AC-31: sin datos se dice, con ceros más abajo; nunca un error.
              <p>Sin datos para el período filtrado.</p>
            ) : (
              <div className="grafico-y-tabla">
                <div className="grafico" aria-hidden="true">
                  <ResponsiveContainer>
                    <PieChart>
                      <Pie
                        data={delGrafico.map((g) => ({ name: g.categoriaNombre, value: Number(g.total) }))}
                        dataKey="value"
                        nameKey="name"
                        outerRadius="70%"
                        /* Sin animación: no aporta nada acá y hace que la primera pintura
                           muestre una torta a medio dibujar. */
                        isAnimationActive={false}
                      >
                        {delGrafico.map((g, i) => (
                          <Cell key={g.categoriaId} fill={COLORES[i % COLORES.length]} />
                        ))}
                      </Pie>
                      <Legend />
                    </PieChart>
                  </ResponsiveContainer>
                </div>

                {/*
                  Los mismos números en texto: el gráfico no puede ser el único medio de
                  acceso a los totales, y cada categoría debe ser identificable sin depender
                  del color ni del mouse (FR-050).
                */}
                <div className="tabla-desplazable">
                <table>
                  <caption>Totales por categoría y moneda</caption>
                  <thead>
                    <tr>
                      <th scope="col">Categoría</th>
                      <th scope="col" className="monto">Total</th>
                      <th scope="col">Moneda</th>
                    </tr>
                  </thead>
                  <tbody>
                    {dashboard.data.gastosPorCategoria.map((g) => {
                      const moneda = porMoneda(g.monedaCodigo);
                      return (
                        <tr key={`${g.categoriaId}-${g.monedaCodigo}`}>
                          <td>{g.categoriaNombre}</td>
                          <td className="monto">
                            {formatearMonto(g.total, moneda?.decimales ?? 2)}
                          </td>
                          <td>{moneda?.nombreParaMostrar ?? g.monedaCodigo}</td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
                </div>
              </div>
            )}
          </section>

          <section aria-labelledby="titulo-balance">
            <h2 id="titulo-balance">Balance por moneda</h2>
            <div className="tabla-desplazable">
            <table>
              <caption>Ingresos, gastos y balance de cada moneda</caption>
              <thead>
                <tr>
                  <th scope="col">Moneda</th>
                  <th scope="col">Ingresos</th>
                  <th scope="col">Gastos</th>
                  <th scope="col">Balance</th>
                </tr>
              </thead>
              <tbody>
                {dashboard.data.balancePorMoneda.map((b) => {
                  const moneda = porMoneda(b.monedaCodigo);
                  const decimales = moneda?.decimales ?? 2;
                  const negativo = Number(b.balance) < 0;
                  return (
                    <tr key={b.monedaCodigo}>
                      <td>{moneda?.nombreParaMostrar ?? b.monedaCodigo}</td>
                      <td className="monto">{formatearMonto(b.totalIngresos, decimales)}</td>
                      <td className="monto">{formatearMonto(b.totalGastos, decimales)}</td>
                      {/*
                        FR-059: el signo va explícito y el negativo se distingue por algo
                        más que el color — la palabra "en rojo" lo dice sin depender de él.
                      */}
                      <td className={`monto${negativo ? ' monto--negativo' : ''}`}>
                        {formatearMonto(b.balance, decimales)}
                        {negativo && ' (en rojo)'}
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
            </div>
          </section>
        </>
      )}
    </>
  );
}

import { useState } from 'react';
import { PieChart, Pie, Cell, ResponsiveContainer } from 'recharts';
import { useMonedas, type Moneda } from '../api/catalogos';
import { useDashboard, type FiltrosDashboard, type TotalPorCategoria } from '../api/dashboard';
import { formatearMonto, formatearConMoneda } from '../comun/formatoDeMonto';

/**
 * Paleta del gráfico. El color **no** es el único medio de identificar una categoría: cada
 * porción tiene su nombre y su total en texto, en la tabla de abajo (FR-050, FR-059).
 */
const COLORES = ['#1a4f8a', '#0f5132', '#8a4b1a', '#5a1a8a', '#8a1a4f', '#1a7a8a', '#4a4a4a'];

export default function Dashboard() {
  const [filtros, setFiltros] = useState<FiltrosDashboard>({});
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
      <h1>Dashboard</h1>

      <form aria-label="Filtros del dashboard" onSubmit={(e) => e.preventDefault()}>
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
              <>
                <div style={{ width: '100%', height: 260 }} aria-hidden="true">
                  <ResponsiveContainer>
                    <PieChart>
                      <Pie
                        data={delGrafico.map((g) => ({ name: g.categoriaNombre, value: Number(g.total) }))}
                        dataKey="value"
                        nameKey="name"
                        outerRadius="80%"
                      >
                        {delGrafico.map((g, i) => (
                          <Cell key={g.categoriaId} fill={COLORES[i % COLORES.length]} />
                        ))}
                      </Pie>
                    </PieChart>
                  </ResponsiveContainer>
                </div>

                {/*
                  Los mismos números en texto: el gráfico no puede ser el único medio de
                  acceso a los totales, y cada categoría debe ser identificable sin depender
                  del color ni del mouse (FR-050).
                */}
                <table>
                  <caption>Totales por categoría y moneda</caption>
                  <thead>
                    <tr>
                      <th scope="col">Categoría</th>
                      <th scope="col">Total</th>
                    </tr>
                  </thead>
                  <tbody>
                    {dashboard.data.gastosPorCategoria.map((g) => {
                      const moneda = porMoneda(g.monedaCodigo);
                      return (
                        <tr key={`${g.categoriaId}-${g.monedaCodigo}`}>
                          <td>{g.categoriaNombre}</td>
                          <td>
                            {moneda ? formatearConMoneda(g.total, moneda) : g.total}
                          </td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </>
            )}
          </section>

          <section aria-labelledby="titulo-balance">
            <h2 id="titulo-balance">Balance por moneda</h2>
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
                      <td>{formatearMonto(b.totalIngresos, decimales)}</td>
                      <td>{formatearMonto(b.totalGastos, decimales)}</td>
                      {/*
                        FR-059: el signo va explícito y el negativo se distingue por algo
                        más que el color — la palabra "en rojo" lo dice sin depender de él.
                      */}
                      <td style={{ color: negativo ? 'var(--peligro)' : undefined }}>
                        {formatearMonto(b.balance, decimales)}
                        {negativo && ' (en rojo)'}
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </section>
        </>
      )}
    </>
  );
}

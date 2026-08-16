import { useMonedas } from '../api/catalogos';
import { useResumen } from '../api/dashboard';
import { formatearMonto } from '../comun/formatoDeMonto';
import MovimientoFormulario from './MovimientoFormulario';

const MESES = [
  'enero', 'febrero', 'marzo', 'abril', 'mayo', 'junio',
  'julio', 'agosto', 'septiembre', 'octubre', 'noviembre', 'diciembre',
];

/** "2026-08-01" → "agosto de 2026", sin construir un Date para no correr la zona horaria. */
function mesDe(fecha: string): string {
  const [anio, mes] = fecha.split('-').map(Number);
  return `${MESES[mes - 1]} de ${anio}`;
}

/**
 * Pantalla principal (FR-060): balance del mes en curso más la carga rápida de un
 * movimiento, que es el camino que la aplicación existe para optimizar (Principio II).
 *
 * El resumen sale de `/api/resumen`, que resuelve el mes en la zona local del usuario y no
 * en la del servidor (FR-032, FR-039).
 */
export default function Principal() {
  const resumen = useResumen();
  const monedas = useMonedas();

  return (
    <>
      <h1>Principal</h1>

      <section className="panel" aria-labelledby="titulo-balance">
        <h2 id="titulo-balance" style={{ marginTop: 0 }}>
          {resumen.data ? `Balance de ${mesDe(resumen.data.desde)}` : 'Balance del mes'}
        </h2>

        {resumen.isPending && <p className="aviso" aria-live="polite">Cargando balance…</p>}

        {resumen.isError && (
          <div role="alert">
            <p className="aviso--error">No se pudo cargar el balance: {resumen.error.message}</p>
            <button type="button" onClick={() => resumen.refetch()}>
              Reintentar
            </button>
          </div>
        )}

        {resumen.data && (
          <div className="tabla-desplazable">
          <table>
            <caption>Ingresos y gastos del mes, por moneda</caption>
            <thead>
              <tr>
                <th scope="col">Moneda</th>
                <th scope="col" className="monto">Ingresado</th>
                <th scope="col" className="monto">Gastado</th>
                <th scope="col" className="monto">Balance</th>
              </tr>
            </thead>
            <tbody>
              {resumen.data.totalesPorMoneda.map((t) => {
                const moneda = monedas.data?.find((m) => m.codigo === t.monedaCodigo);
                const decimales = moneda?.decimales ?? 2;
                const negativo = Number(t.balance) < 0;
                return (
                  <tr key={t.monedaCodigo}>
                    <td>{moneda?.nombreParaMostrar ?? t.monedaCodigo}</td>
                    <td className="monto">{formatearMonto(t.totalIngresos, decimales)}</td>
                    <td className="monto">{formatearMonto(t.totalGastos, decimales)}</td>
                    {/*
                      FR-059: el signo va explícito y el negativo se distingue por texto
                      además del color, para no depender de él.
                    */}
                    <td className={`monto${negativo ? ' monto--negativo' : ''}`}>
                      {formatearMonto(t.balance, decimales)}
                      {negativo && ' (en rojo)'}
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
          </div>
        )}
      </section>

      <section className="panel" aria-labelledby="titulo-carga">
        <h2 id="titulo-carga" style={{ marginTop: 0 }}>
          Carga rápida
        </h2>
        <MovimientoFormulario compacto />
      </section>
    </>
  );
}

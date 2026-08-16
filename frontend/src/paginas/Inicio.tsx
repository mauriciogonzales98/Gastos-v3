import { Link } from 'react-router';
import { useMonedas } from '../api/catalogos';
import { useResumen } from '../api/dashboard';
import { formatearMonto } from '../comun/formatoDeMonto';

/**
 * Pantalla principal: destino tras autenticar (FR-060). Muestra el total ingresado y el
 * gastado del mes actual, discriminado por moneda (FR-032, AC-30, AC-43).
 */
export default function Inicio() {
  const resumen = useResumen();
  const monedas = useMonedas();

  return (
    <>
      <h1>Resumen del mes</h1>

      {resumen.isPending && <p aria-live="polite">Cargando resumen…</p>}

      {resumen.isError && (
        <div role="alert">
          <p>No se pudo cargar el resumen: {resumen.error.message}</p>
          <button type="button" onClick={() => resumen.refetch()}>
            Reintentar
          </button>
        </div>
      )}

      {resumen.data && (
        <>
          <p>
            Del {resumen.data.desde} al {resumen.data.hasta}
          </p>

          <table>
            <caption>Ingresos y gastos del mes, por moneda</caption>
            <thead>
              <tr>
                <th scope="col">Moneda</th>
                <th scope="col">Ingresado</th>
                <th scope="col">Gastado</th>
                <th scope="col">Balance</th>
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
                    <td>{formatearMonto(t.totalIngresos, decimales)}</td>
                    <td>{formatearMonto(t.totalGastos, decimales)}</td>
                    <td style={{ color: negativo ? 'var(--peligro)' : undefined }}>
                      {formatearMonto(t.balance, decimales)}
                      {negativo && ' (en rojo)'}
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>

          <p>
            <Link to="/movimientos/nuevo">Registrar un movimiento</Link>
          </p>
        </>
      )}
    </>
  );
}

/**
 * Confirmación explícita antes de eliminar, indicando qué se va a eliminar (FR-046, AC-21).
 * Cancelar deja el movimiento donde estaba.
 */
export default function ConfirmarEliminacion({
  descripcion,
  alConfirmar,
  alCancelar,
  enCurso = false,
}: {
  descripcion: string;
  alConfirmar: () => void;
  alCancelar: () => void;
  enCurso?: boolean;
}) {
  return (
    <div
      role="alertdialog"
      aria-modal="true"
      aria-labelledby="confirmar-titulo"
      style={{
        border: '1px solid var(--borde)',
        borderRadius: 'var(--radio)',
        padding: 'calc(var(--espacio) * 2)',
        background: 'var(--fondo-alterno)',
        marginBottom: 'var(--espacio)',
      }}
    >
      <p id="confirmar-titulo">
        ¿Eliminar <strong>{descripcion}</strong>? Esta acción no se puede deshacer.
      </p>
      <button type="button" onClick={alConfirmar} disabled={enCurso}>
        {enCurso ? 'Eliminando…' : 'Eliminar'}
      </button>{' '}
      <button type="button" onClick={alCancelar} autoFocus>
        Cancelar
      </button>
    </div>
  );
}

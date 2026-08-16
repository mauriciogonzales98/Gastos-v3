import { useId } from 'react';
import Obligatorio from './Obligatorio';
import { alTipear } from '../comun/formatoDeMonto';

/**
 * Campo de monto con separador de miles a medida que se escribe (FR-062).
 *
 * No es `<input type="number">`: los navegadores rechazan valores con separadores de miles,
 * así que un campo numérico no puede mostrar `1.234.567,89`. Con `type="text"` más
 * `inputMode="decimal"` el teclado táctil sigue abriendo el pad numérico, que es lo que
 * importa ahora que el formulario tiene que funcionar en pantalla de teléfono (FR-065).
 *
 * El valor se mantiene en formato local; convertirlo al decimal con punto que espera el
 * contrato es responsabilidad de quien lo envía (`aDecimalDeApi`).
 */
export default function CampoDeMonto({
  etiqueta = 'Monto',
  valor,
  alCambiar,
  decimales,
  error,
  requerido = true,
}: {
  etiqueta?: string;
  valor: string;
  alCambiar: (v: string) => void;
  /** Sale del catálogo de monedas, nunca de una constante (FR-012, SC-008). */
  decimales: number;
  error?: string;
  requerido?: boolean;
}) {
  const id = useId();
  const idError = `${id}-error`;

  return (
    <p className="campo">
      <label className="campo__etiqueta" htmlFor={id}>
        {etiqueta}
        {requerido && <Obligatorio />}
      </label>
      <input
        id={id}
        type="text"
        inputMode="decimal"
        autoComplete="off"
        value={valor}
        required={requerido}
        aria-invalid={error ? true : undefined}
        aria-describedby={error ? idError : undefined}
        onKeyDown={(e) => {
          // Una moneda sin centavos no admite parte decimal: se bloquea el separador en vez
          // de descartarlo después. Si se lo dejara pasar, los dígitos que vinieran detrás
          // se promoverían a enteros y "1234,56" terminaría valiendo 123456.
          if (decimales === 0 && (e.key === '.' || e.key === ',')) {
            e.preventDefault();
            return;
          }

          // La tecla `.` del pad numérico es la que está a mano, pero en este formato el
          // punto significa miles. Se la traduce a coma acá, antes de que entre al valor:
          // más abajo ya sería imposible distinguirla de un separador de miles propio.
          if (e.key === '.') {
            e.preventDefault();
            const destino = e.currentTarget;
            const { selectionStart, selectionEnd, value } = destino;
            const conComa =
              value.slice(0, selectionStart ?? value.length) +
              ',' +
              value.slice(selectionEnd ?? value.length);
            alCambiar(alTipear(conComa, decimales));
          }
        }}
        onChange={(e) => alCambiar(alTipear(e.target.value, decimales))}
      />
      {error && (
        <span id={idError} role="alert" className="campo__error">
          {error}
        </span>
      )}
    </p>
  );
}

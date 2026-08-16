import { useId } from 'react';
import type { Moneda } from '../api/catalogos';

/**
 * Selector alimentado por el catálogo del servidor (FR-026). No contiene ninguna lista de
 * monedas: agregar una fila a la tabla alcanza para que aparezca acá (SC-008, AC-49).
 */
export default function SelectorMoneda({
  monedas,
  valor,
  alCambiar,
}: {
  monedas: Moneda[];
  valor: string;
  alCambiar: (codigo: string) => void;
}) {
  const id = useId();

  return (
    <p className="campo">
      <label className="campo__etiqueta" htmlFor={id}>
        Moneda
      </label>
      <select id={id} value={valor} onChange={(e) => alCambiar(e.target.value)}>
        {monedas.map((m) => (
          // El nombre para mostrar, no el código: es el mismo que usa el listado (FR-026).
          <option key={m.codigo} value={m.codigo}>
            {m.nombreParaMostrar}
          </option>
        ))}
      </select>
    </p>
  );
}

import { useId } from 'react';
import Obligatorio from './Obligatorio';
import type { Categoria } from '../api/catalogos';

/**
 * Ofrece únicamente las categorías activas del tipo que se está cargando (FR-010, AC-10).
 * El tipo lo decide quien lo usa: cambiarlo repuebla este selector (FR-044).
 */
export default function SelectorCategoria({
  categorias,
  valor,
  alCambiar,
  error,
}: {
  categorias: Categoria[];
  valor: number | '';
  alCambiar: (id: number | '') => void;
  error?: string;
}) {
  const id = useId();
  const idError = `${id}-error`;

  return (
    <p className="campo">
      <label className="campo__etiqueta" htmlFor={id}>
        Categoría
        <Obligatorio />
      </label>
      <select
        id={id}
        value={valor}
        required
        aria-invalid={error ? true : undefined}
        aria-describedby={error ? idError : undefined}
        onChange={(e) => alCambiar(e.target.value === '' ? '' : Number(e.target.value))}
      >
        <option value="">Elegí una categoría</option>
        {categorias.map((c) => (
          <option key={c.id} value={c.id}>
            {c.nombre}
          </option>
        ))}
      </select>
      {error && (
        <span id={idError} role="alert" className="campo__error">
          {error}
        </span>
      )}
    </p>
  );
}

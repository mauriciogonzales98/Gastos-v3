import { useId } from 'react';
import Obligatorio from './Obligatorio';

/**
 * Campo con etiqueta asociada y error anunciado. FR-048 exige etiqueta por control y foco
 * visible; el `aria-describedby` hace que un lector de pantalla lea el motivo del rechazo.
 */
export default function CampoDeTexto({
  etiqueta,
  tipo = 'text',
  valor,
  alCambiar,
  error,
  ...resto
}: {
  etiqueta: string;
  tipo?: string;
  valor: string;
  alCambiar: (v: string) => void;
  error?: string;
} & Omit<React.InputHTMLAttributes<HTMLInputElement>, 'value' | 'onChange' | 'type'>) {
  const id = useId();
  const idError = `${id}-error`;

  return (
    <p className="campo">
      <label className="campo__etiqueta" htmlFor={id}>
        {etiqueta}
        {resto.required && <Obligatorio />}
      </label>
      <input
        id={id}
        type={tipo}
        value={valor}
        onChange={(e) => alCambiar(e.target.value)}
        aria-invalid={error ? true : undefined}
        aria-describedby={error ? idError : undefined}
        {...resto}
      />
      {error && (
        <span id={idError} role="alert" className="campo__error">
          {error}
        </span>
      )}
    </p>
  );
}

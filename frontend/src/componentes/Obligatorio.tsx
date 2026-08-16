/**
 * Marca visual de campo obligatorio.
 *
 * `aria-hidden` a propósito: quien usa un lector de pantalla ya escucha "obligatorio" por
 * el atributo `required` del control. Anunciar además un asterisco sería ruido.
 */
export default function Obligatorio() {
  return (
    <span className="campo__obligatorio" aria-hidden="true" title="Obligatorio">
      *
    </span>
  );
}

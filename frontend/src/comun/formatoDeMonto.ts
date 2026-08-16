/**
 * Formato de montos según la convención local: punto para miles, coma para decimales
 * (FR-051, FR-062).
 *
 * La cantidad de decimales sale siempre del catálogo de monedas, nunca de una constante:
 * es lo que hace cierto que sumar una moneda no requiera cambios de código (FR-012, SC-008).
 * Un formateador con `minimumFractionDigits: 2` fijo pasaría todos los tests de hoy y
 * rompería la primera vez que se agregue una moneda sin centavos.
 */

const SEPARADOR_MILES = '.';
const SEPARADOR_DECIMAL = ',';

/** Formatea para mostrar: 1234.56 con 2 decimales → "1.234,56". */
export function formatearMonto(monto: number | string, decimales: number): string {
  const numero = typeof monto === 'string' ? Number(monto) : monto;
  if (!Number.isFinite(numero)) return '';

  const [entero, decimal = ''] = numero.toFixed(decimales).split('.');
  const conMiles = agruparMiles(entero);
  return decimales > 0 ? `${conMiles}${SEPARADOR_DECIMAL}${decimal}` : conMiles;
}

/** Formatea un monto con el nombre de su moneda, como exige FR-051. */
export function formatearConMoneda(
  monto: number | string,
  moneda: { nombreParaMostrar: string; decimales: number },
): string {
  return `${formatearMonto(monto, moneda.decimales)} ${moneda.nombreParaMostrar}`;
}

/**
 * Normaliza lo que la persona escribió a la forma que espera la API: decimal con punto y
 * sin separadores de miles. Devuelve null si no es un número.
 */
export function aDecimalDeApi(entrada: string): string | null {
  const limpio = entrada.replaceAll(SEPARADOR_MILES, '').replace(SEPARADOR_DECIMAL, '.').trim();
  if (limpio === '' || !/^\d*\.?\d*$/.test(limpio) || limpio === '.') return null;
  return limpio;
}

/**
 * Reformatea lo tipeado, dejando el separador de miles a medida que se escribe.
 *
 * Acá el punto es **siempre** separador de miles y se descarta, porque es lo que el propio
 * formateador acaba de insertar. El punto que la persona teclea —el del pad numérico— lo
 * convierte a coma el componente antes de llegar acá: a esta altura la cadena ya no permite
 * distinguir uno del otro.
 */
export function alTipear(entrada: string, decimales: number): string {
  const soloDigitosYComa = entrada.replaceAll(SEPARADOR_MILES, '').replace(/[^\d,]/g, '');

  if (decimales === 0) {
    // Una moneda sin centavos no admite parte decimal: se descarta lo que siga a la coma.
    return agruparMiles(soloDigitosYComa.split(SEPARADOR_DECIMAL)[0]);
  }

  const [entero, ...resto] = soloDigitosYComa.split(SEPARADOR_DECIMAL);
  const agrupado = agruparMiles(entero);

  // Sin coma tipeada todavía: no la agregamos por nuestra cuenta.
  if (resto.length === 0) return agrupado;

  const decimal = resto.join('').slice(0, decimales);
  return `${agrupado}${SEPARADOR_DECIMAL}${decimal}`;
}

function agruparMiles(entero: string): string {
  const sinCeros = entero.replace(/^0+(?=\d)/, '');
  return sinCeros.replace(/\B(?=(\d{3})+(?!\d))/g, SEPARADOR_MILES);
}

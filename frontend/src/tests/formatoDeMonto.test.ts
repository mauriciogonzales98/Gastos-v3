import { describe, it, expect } from 'vitest';
import { formatearMonto, formatearConMoneda, aDecimalDeApi, alTipear } from '../comun/formatoDeMonto';

const peso = { nombreParaMostrar: 'Peso argentino', decimales: 2 };
const yen = { nombreParaMostrar: 'Yen japonés', decimales: 0 };

describe('formatearMonto', () => {
  it('agrupa miles con punto y separa decimales con coma', () => {
    expect(formatearMonto(1234567.89, 2)).toBe('1.234.567,89');
    expect(formatearMonto(1234.5, 2)).toBe('1.234,50');
    expect(formatearMonto(0.05, 2)).toBe('0,05');
  });

  it('respeta los decimales de cada moneda (FR-051, SC-008)', () => {
    // La misma cifra, dos monedas: lo que cambia es el dato, no el código.
    expect(formatearMonto(1234, peso.decimales)).toBe('1.234,00');
    expect(formatearMonto(1234, yen.decimales)).toBe('1.234');
  });

  it('no inventa centavos en una moneda sin decimales', () => {
    expect(formatearMonto(1234.0, 0)).toBe('1.234');
    expect(formatearMonto('999', 0)).toBe('999');
  });

  it('acepta el monto como string, que es como viaja en la API', () => {
    expect(formatearMonto('1234.56', 2)).toBe('1.234,56');
  });
});

describe('formatearConMoneda', () => {
  it('acompaña el monto con el nombre de su moneda (FR-051)', () => {
    expect(formatearConMoneda('1234.56', peso)).toBe('1.234,56 Peso argentino');
    expect(formatearConMoneda('1234', yen)).toBe('1.234 Yen japonés');
  });
});

describe('aDecimalDeApi', () => {
  it('convierte el formato local al decimal con punto que espera el contrato', () => {
    expect(aDecimalDeApi('1.234.567,89')).toBe('1234567.89');
    expect(aDecimalDeApi('1.234,5')).toBe('1234.5');
    expect(aDecimalDeApi('500')).toBe('500');
  });

  it('devuelve null ante algo que no es un número', () => {
    expect(aDecimalDeApi('')).toBeNull();
    expect(aDecimalDeApi('abc')).toBeNull();
    expect(aDecimalDeApi(',')).toBeNull();
  });
});

describe('alTipear', () => {
  it('va poniendo el separador de miles a medida que se escribe', () => {
    expect(alTipear('1', 2)).toBe('1');
    expect(alTipear('1234', 2)).toBe('1.234');
    expect(alTipear('1234567', 2)).toBe('1.234.567');
  });

  it('descarta el punto como separador de miles ya insertado', () => {
    // El punto que teclea la persona lo convierte a coma el componente antes de llegar acá
    // (FR-062); a esta altura un punto solo puede ser un separador de miles propio.
    expect(alTipear('1.234,5', 2)).toBe('1.234,5');
    expect(alTipear('1234,5', 2)).toBe('1.234,5');
  });

  it('no agrega coma antes de que la persona la escriba', () => {
    expect(alTipear('1234', 2)).toBe('1.234');
    expect(alTipear('1234,', 2)).toBe('1.234,');
  });

  it('recorta los decimales al máximo que admite la moneda', () => {
    expect(alTipear('10,999', 2)).toBe('10,99');
    expect(alTipear('10,9', 1)).toBe('10,9');
  });

  it('en una moneda sin decimales ignora la coma', () => {
    expect(alTipear('1234,56', 0)).toBe('1.234');
    expect(alTipear('1.234,56', 0)).toBe('1.234');
  });

  it('descarta caracteres que no son dígitos', () => {
    expect(alTipear('1a2b3c', 2)).toBe('123');
    expect(alTipear('$ 1.234', 2)).toBe('1.234');
  });

  it('el ciclo completo tipear → API conserva el valor', () => {
    const tipeado = alTipear('1234567,89', 2);
    expect(tipeado).toBe('1.234.567,89');
    expect(aDecimalDeApi(tipeado)).toBe('1234567.89');
  });
});

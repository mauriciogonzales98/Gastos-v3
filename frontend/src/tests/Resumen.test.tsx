import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest';
import { screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { montar, respuesta } from './utilidades';
import Resumen from '../paginas/Resumen';
import Principal from '../paginas/Principal';

const ARS = { codigo: 'ARS', nombreParaMostrar: 'Peso argentino', decimales: 2, esPredeterminada: true };
const USD = { codigo: 'USD', nombreParaMostrar: 'Dólar estadounidense', decimales: 2, esPredeterminada: false };

const fetchSimulado = vi.fn();
let consultas: string[] = [];

function simular(dashboard: unknown, resumen: unknown = null, alPedir?: () => Response) {
  consultas = [];
  fetchSimulado.mockImplementation((ruta: string) => {
    if (ruta === '/api/monedas') return Promise.resolve(respuesta(200, [ARS, USD]));
    if (ruta.startsWith('/api/dashboard')) {
      consultas.push(ruta);
      return Promise.resolve(alPedir?.() ?? respuesta(200, dashboard));
    }
    if (ruta === '/api/resumen') return Promise.resolve(respuesta(200, resumen));
    return Promise.resolve(respuesta(404, {}));
  });
}

const SIN_DATOS = {
  desde: '2026-08-01',
  hasta: '2026-08-31',
  gastosPorCategoria: [],
  balancePorMoneda: [
    { monedaCodigo: 'ARS', totalIngresos: '0.00', totalGastos: '0.00', balance: '0.00' },
    { monedaCodigo: 'USD', totalIngresos: '0.00', totalGastos: '0.00', balance: '0.00' },
  ],
};

const CON_DOS_MONEDAS = {
  desde: '2026-08-01',
  hasta: '2026-08-31',
  gastosPorCategoria: [
    { categoriaId: 1, categoriaNombre: 'Comida', monedaCodigo: 'ARS', total: '3000.00' },
    { categoriaId: 2, categoriaNombre: 'Transporte', monedaCodigo: 'ARS', total: '1200.50' },
    { categoriaId: 1, categoriaNombre: 'Comida', monedaCodigo: 'USD', total: '50.00' },
  ],
  balancePorMoneda: [
    { monedaCodigo: 'ARS', totalIngresos: '5000.00', totalGastos: '4200.50', balance: '799.50' },
    { monedaCodigo: 'USD', totalIngresos: '20.00', totalGastos: '50.00', balance: '-30.00' },
  ],
};

beforeEach(() => {
  fetchSimulado.mockReset();
  vi.stubGlobal('fetch', fetchSimulado);
});

afterEach(() => vi.unstubAllGlobals());

describe('Resumen', () => {
  it('cada categoría es localizable por su nombre y su total en texto (FR-050)', async () => {
    simular(CON_DOS_MONEDAS);
    montar(<Resumen />);

    const tabla = await screen.findByRole('table', { name: /totales por categoría/i });
    // Sin depender del color ni de pasar el mouse por el gráfico. "Comida" aparece dos
    // veces porque tiene gastos en las dos monedas, cada uno con su propio total.
    expect(within(tabla).getAllByText('Comida')).toHaveLength(2);
    expect(within(tabla).getByText('3.000,00')).toBeInTheDocument();
    expect(within(tabla).getByText('1.200,50')).toBeInTheDocument();
    // La moneda va en su propia columna, sin repetirse dentro de la cifra (FR-026).
    expect(within(tabla).getAllByText('Peso argentino')).toHaveLength(2);
  });

  it('muestra un bloque por moneda y ningún total consolidado (SC-007)', async () => {
    simular(CON_DOS_MONEDAS);
    montar(<Resumen />);

    const balance = await screen.findByRole('table', { name: /ingresos, gastos y balance/i });
    expect(within(balance).getByText('Peso argentino')).toBeInTheDocument();
    expect(within(balance).getByText('Dólar estadounidense')).toBeInTheDocument();
    // Dos filas de datos: una por moneda. Una tercera sería un consolidado.
    expect(within(balance).getAllByRole('row')).toHaveLength(3);  // encabezado + 2
  });

  it('el balance negativo lleva su signo y algo más que el color (FR-059)', async () => {
    simular(CON_DOS_MONEDAS);
    montar(<Resumen />);

    const balance = await screen.findByRole('table', { name: /ingresos, gastos y balance/i });
    expect(within(balance).getByText(/-30,00 \(en rojo\)/)).toBeInTheDocument();
  });

  it('las categorías vienen ordenadas por total descendente (FR-059)', async () => {
    simular(CON_DOS_MONEDAS);
    montar(<Resumen />);

    const tabla = await screen.findByRole('table', { name: /totales por categoría/i });
    const filas = within(tabla).getAllByRole('row').slice(1);
    // Se respeta el orden que manda el servidor, no se reordena en el cliente.
    expect(within(filas[0]).getByText('Comida')).toBeInTheDocument();
    expect(within(filas[1]).getByText('Transporte')).toBeInTheDocument();
  });

  it('sin datos lo dice y muestra ceros, sin parecer un error (AC-31, SC-009)', async () => {
    simular(SIN_DATOS);
    montar(<Resumen />);

    expect(await screen.findByText(/sin datos para el período filtrado/i)).toBeInTheDocument();
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();

    const balance = screen.getByRole('table', { name: /ingresos, gastos y balance/i });
    expect(within(balance).getAllByText('0,00').length).toBeGreaterThanOrEqual(6);
  });

  it('el filtro de moneda se manda al servidor (AC-46)', async () => {
    simular(CON_DOS_MONEDAS);
    const usuario = userEvent.setup();
    montar(<Resumen />);
    await screen.findByRole('table', { name: /totales por categoría/i });

    // Etiqueta exacta: /moneda/i también matchearía la sección "Balance por moneda".
    await usuario.selectOptions(screen.getByLabelText('Moneda'), 'USD');

    expect(consultas.at(-1)).toContain('monedaCodigo=USD');
  });

  it('una falla de comunicación se informa y ofrece reintentar (FR-054)', async () => {
    simular(CON_DOS_MONEDAS, null, () => respuesta(500, { detail: 'Se cayó la conexión.' }));
    montar(<Resumen />);

    expect(await screen.findByRole('alert')).toHaveTextContent(/no se pudieron cargar/i);
    // Distinguible del período vacío, que tiene su propio mensaje.
    expect(screen.queryByText(/sin datos para el período filtrado/i)).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: /reintentar/i })).toBeInTheDocument();
  });
});

describe('Principal', () => {
  const RESUMEN = {
    desde: '2026-08-01',
    hasta: '2026-08-31',
    totalesPorMoneda: [
      { monedaCodigo: 'ARS', totalIngresos: '5000.00', totalGastos: '1200.00', balance: '3800.00' },
      { monedaCodigo: 'USD', totalIngresos: '100.00', totalGastos: '0.00', balance: '100.00' },
    ],
  };

  it('muestra ingresos y gastos del mes por moneda, por separado (AC-43)', async () => {
    simular(SIN_DATOS, RESUMEN);
    montar(<Principal />);

    const tabla = await screen.findByRole('table', { name: /ingresos y gastos del mes/i });
    const filas = within(tabla).getAllByRole('row').slice(1);
    expect(filas).toHaveLength(2);

    const pesos = filas.find((f) => within(f).queryByText('Peso argentino'))!;
    expect(within(pesos).getByText('5.000,00')).toBeInTheDocument();
    expect(within(pesos).getByText('1.200,00')).toBeInTheDocument();
  });
});

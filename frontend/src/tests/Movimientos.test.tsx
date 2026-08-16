import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest';
import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { montar, respuesta } from './utilidades';
import Movimientos from '../paginas/Movimientos';

const ARS = { codigo: 'ARS', nombreParaMostrar: 'Peso argentino', decimales: 2, esPredeterminada: true };
const USD = { codigo: 'USD', nombreParaMostrar: 'Dólar estadounidense', decimales: 2, esPredeterminada: false };
const COMIDA = { id: 1, nombre: 'Comida', tipo: 'gasto', esDelSistema: true, activa: true };

function movimiento(id: number, extra: Record<string, unknown> = {}) {
  return {
    id,
    tipo: 'gasto',
    monto: '1234.56',
    moneda: ARS,
    categoria: COMIDA,
    fecha: '2026-08-10',
    nota: null,
    ...extra,
  };
}

const fetchSimulado = vi.fn();
/** Query strings con las que se pidió el listado, en orden. */
let consultas: string[] = [];

function simular(pagina: Record<string, unknown> = {}, alListar?: () => Response) {
  consultas = [];
  fetchSimulado.mockImplementation((ruta: string, opciones?: RequestInit) => {
    if (ruta === '/api/monedas') return Promise.resolve(respuesta(200, [ARS, USD]));
    if (ruta.startsWith('/api/categorias')) return Promise.resolve(respuesta(200, [COMIDA]));
    if (ruta.startsWith('/api/movimientos?')) {
      const consulta = ruta.split('?')[1];
      consultas.push(consulta);
      // El servidor devuelve la página que se le pidió: si el mock la fijara, "Siguiente"
      // quedaría deshabilitado y el test pasaría o fallaría por el motivo equivocado.
      const pedida = Number(new URLSearchParams(consulta).get('pagina') ?? 1);
      return Promise.resolve(
        alListar?.() ??
          respuesta(200, {
            items: [movimiento(1)], tamanoPagina: 50, total: 1, ...pagina, pagina: pedida,
          }),
      );
    }
    if (opciones?.method === 'DELETE') return Promise.resolve(respuesta(204));
    return Promise.resolve(respuesta(404, {}));
  });
}

beforeEach(() => {
  fetchSimulado.mockReset();
  vi.stubGlobal('fetch', fetchSimulado);
});

afterEach(() => vi.unstubAllGlobals());

describe('Movimientos', () => {
  it('muestra el monto con su moneda y la categoría (AC-44, FR-051)', async () => {
    simular();
    montar(<Movimientos />);

    const tabla = await screen.findByRole('table');
    const fila = within(tabla).getByRole('row', { name: /1\.234,56/ });
    // Monto y moneda en columnas separadas; FR-026 exige el nombre para mostrar.
    expect(within(fila).getByText('1.234,56')).toBeInTheDocument();
    expect(within(fila).getByText('Peso argentino')).toBeInTheDocument();
    expect(within(fila).getByText('Comida')).toBeInTheDocument();
  });

  it('la nota se muestra como texto, sin interpretar marcado (FR-061)', async () => {
    simular({ items: [movimiento(1, { nota: '<b>ojo</b>' })] });
    montar(<Movimientos />);

    // El texto aparece literal; si se interpretara, no habría un nodo con ese contenido.
    expect(await screen.findByText('<b>ojo</b>')).toBeInTheDocument();
    expect(document.querySelector('td b')).toBeNull();
  });

  it('cambiar un filtro vuelve a la primera página (FR-038)', async () => {
    simular({ total: 120 });
    const usuario = userEvent.setup();
    montar(<Movimientos />);
    await screen.findByText('1.234,56');

    await usuario.click(screen.getByRole('button', { name: 'Siguiente' }));
    await waitFor(() => expect(consultas.some((c) => c.includes('pagina=2'))).toBe(true));

    await usuario.selectOptions(screen.getByLabelText(/moneda/i), 'USD');

    await waitFor(() => {
      const ultima = consultas.at(-1)!;
      expect(ultima).toContain('monedaCodigo=USD');
      expect(ultima).toContain('pagina=1');
    });
  });

  it('al navegar entre páginas conserva los filtros vigentes (FR-038)', async () => {
    simular({ total: 120 });
    const usuario = userEvent.setup();
    montar(<Movimientos />);
    await screen.findByText('1.234,56');

    await usuario.selectOptions(screen.getByLabelText(/moneda/i), 'USD');
    await waitFor(() => expect(consultas.at(-1)).toContain('monedaCodigo=USD'));

    await usuario.click(screen.getByRole('button', { name: 'Siguiente' }));

    await waitFor(() => {
      const ultima = consultas.at(-1)!;
      expect(ultima).toContain('monedaCodigo=USD');  // el filtro sobrevive
      expect(ultima).toContain('pagina=2');
    });
  });

  it('informa el total de coincidencias del filtro, no de la página (FR-038)', async () => {
    simular({ total: 120 });
    montar(<Movimientos />);

    expect(await screen.findByText(/de 120 movimientos/)).toBeInTheDocument();
  });

  it('la acción de limpiar filtros aparece solo si hay filtros (FR-064)', async () => {
    simular();
    const usuario = userEvent.setup();
    montar(<Movimientos />);
    await screen.findByText('1.234,56');

    expect(screen.queryByRole('button', { name: /limpiar filtros/i })).not.toBeInTheDocument();

    await usuario.selectOptions(screen.getByLabelText(/moneda/i), 'USD');
    const limpiar = await screen.findByRole('button', { name: /limpiar filtros/i });

    await usuario.click(limpiar);

    await waitFor(() => {
      const ultima = consultas.at(-1)!;
      expect(ultima).not.toContain('monedaCodigo');
      expect(ultima).toContain('pagina=1');
    });
    expect(screen.queryByRole('button', { name: /limpiar filtros/i })).not.toBeInTheDocument();
  });

  it('eliminar pide confirmación explícita y cancelar deja el movimiento (AC-21, FR-046)', async () => {
    simular();
    const usuario = userEvent.setup();
    montar(<Movimientos />);
    await screen.findByText('1.234,56');

    await usuario.click(screen.getByRole('button', { name: 'Eliminar' }));

    const dialogo = screen.getByRole('alertdialog');
    // La confirmación indica QUÉ se va a eliminar, no solo "¿estás seguro?" (FR-046).
    expect(dialogo).toHaveTextContent('1.234,56 Peso argentino');
    expect(dialogo).toHaveTextContent('Comida');

    await usuario.click(within(dialogo).getByRole('button', { name: 'Cancelar' }));

    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument();
    // Cancelar no manda ningún DELETE: el movimiento permanece.
    expect(fetchSimulado.mock.calls.some(([, o]) => o?.method === 'DELETE')).toBe(false);
    expect(screen.getByText('1.234,56')).toBeInTheDocument();
  });

  it('confirmar la eliminación manda el DELETE del movimiento correcto', async () => {
    simular();
    const usuario = userEvent.setup();
    montar(<Movimientos />);
    await screen.findByText('1.234,56');

    await usuario.click(screen.getByRole('button', { name: 'Eliminar' }));
    const dialogo = screen.getByRole('alertdialog');
    await usuario.click(within(dialogo).getByRole('button', { name: 'Eliminar' }));

    await waitFor(() => {
      const borrado = fetchSimulado.mock.calls.find(([, o]) => o?.method === 'DELETE');
      expect(borrado).toBeTruthy();
      expect(borrado![0]).toBe('/api/movimientos/1');
    });
  });

  it('un período sin resultados lo dice, y no parece un error (AC-31)', async () => {
    simular({ items: [], total: 0 });
    montar(<Movimientos />);

    expect(await screen.findByText(/no hay movimientos en el período filtrado/i)).toBeInTheDocument();
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });

  it('una falla de comunicación se informa como tal y ofrece reintentar (FR-054)', async () => {
    simular({}, () => respuesta(500, { detail: 'Se cayó la conexión.' }));
    montar(<Movimientos />);

    const error = await screen.findByRole('alert');
    expect(error).toHaveTextContent(/no se pudieron cargar/i);
    // Distinguible de un período vacío: aquel muestra su propio mensaje, no un alert.
    expect(screen.queryByText(/no hay movimientos en el período filtrado/i)).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: /reintentar/i })).toBeInTheDocument();
  });
});

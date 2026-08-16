import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest';
import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { montar, respuesta } from './utilidades';
import Categorias from '../paginas/Categorias';

const PREDEFINIDA = { id: 1, nombre: 'Comida', tipo: 'gasto', esDelSistema: true, activa: true };
const PROPIA = { id: 50, nombre: 'Mascotas', tipo: 'gasto', esDelSistema: false, activa: true };
const DE_INGRESO = { id: 8, nombre: 'Sueldo', tipo: 'ingreso', esDelSistema: true, activa: true };

const fetchSimulado = vi.fn();

function simular(alMutar?: (opciones: RequestInit) => Response) {
  fetchSimulado.mockImplementation((ruta: string, opciones?: RequestInit) => {
    if (opciones?.method && opciones.method !== 'GET') {
      return Promise.resolve(alMutar?.(opciones) ?? respuesta(200, {}));
    }
    if (ruta.startsWith('/api/categorias?tipo=gasto')) {
      return Promise.resolve(respuesta(200, [PREDEFINIDA, PROPIA]));
    }
    if (ruta.startsWith('/api/categorias?tipo=ingreso')) {
      return Promise.resolve(respuesta(200, [DE_INGRESO]));
    }
    return Promise.resolve(respuesta(404, {}));
  });
}

beforeEach(() => {
  fetchSimulado.mockReset();
  vi.stubGlobal('fetch', fetchSimulado);
});

afterEach(() => vi.unstubAllGlobals());

const filaDe = (nombre: string) =>
  screen.getByRole('row', { name: new RegExp(nombre) });

describe('Categorias', () => {
  it('distingue las predefinidas de las propias y no ofrece acciones sobre las primeras (AC-11)', async () => {
    simular();
    montar(<Categorias />);
    await screen.findByRole('table');

    const predefinida = filaDe('Comida');
    expect(within(predefinida).getByText('Predefinida')).toBeInTheDocument();
    // No se ocultan: se muestran sin acciones, para que se entienda que existen.
    expect(within(predefinida).queryByRole('button', { name: /renombrar/i })).not.toBeInTheDocument();
    expect(within(predefinida).queryByRole('button', { name: /dar de baja/i })).not.toBeInTheDocument();

    const propia = filaDe('Mascotas');
    expect(within(propia).getByText('Propia')).toBeInTheDocument();
    expect(within(propia).getByRole('button', { name: /renombrar/i })).toBeInTheDocument();
  });

  it('crea una categoría propia del tipo en curso (AC-12)', async () => {
    simular();
    const usuario = userEvent.setup();
    montar(<Categorias />);
    await screen.findByRole('table');

    await usuario.type(screen.getByLabelText(/nombre de la categoría nueva/i), 'Regalos');
    await usuario.click(screen.getByRole('button', { name: /crear categoría/i }));

    await waitFor(() => {
      const post = fetchSimulado.mock.calls.find(([, o]) => o?.method === 'POST');
      expect(JSON.parse(post![1].body)).toEqual({ nombre: 'Regalos', tipo: 'gasto' });
    });
  });

  it('cambiar el tipo muestra las categorías de ese tipo (FR-010)', async () => {
    simular();
    const usuario = userEvent.setup();
    montar(<Categorias />);
    await screen.findByRole('table');

    await usuario.click(screen.getByRole('button', { name: 'Ingresos' }));

    expect(await screen.findByText('Sueldo')).toBeInTheDocument();
    expect(screen.queryByText('Mascotas')).not.toBeInTheDocument();
  });

  it('renombrar una categoría propia manda PUT con el nombre nuevo (AC-13)', async () => {
    simular();
    const usuario = userEvent.setup();
    montar(<Categorias />);
    await screen.findByRole('table');

    await usuario.click(within(filaDe('Mascotas')).getByRole('button', { name: /renombrar/i }));

    const campo = screen.getByLabelText(/nuevo nombre de mascotas/i);
    await usuario.clear(campo);
    await usuario.type(campo, 'Veterinaria');
    await usuario.click(screen.getByRole('button', { name: 'Guardar' }));

    await waitFor(() => {
      const put = fetchSimulado.mock.calls.find(([, o]) => o?.method === 'PUT');
      expect(put![0]).toBe('/api/categorias/50');
      expect(JSON.parse(put![1].body)).toEqual({ nombre: 'Veterinaria' });
    });
  });

  it('dar de baja pide confirmación y cancelar no la da de baja (FR-046)', async () => {
    simular();
    const usuario = userEvent.setup();
    montar(<Categorias />);
    await screen.findByRole('table');

    await usuario.click(within(filaDe('Mascotas')).getByRole('button', { name: /dar de baja/i }));

    const dialogo = screen.getByRole('alertdialog');
    expect(dialogo).toHaveTextContent('Mascotas');

    await usuario.click(within(dialogo).getByRole('button', { name: 'Cancelar' }));

    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument();
    expect(fetchSimulado.mock.calls.some(([, o]) => o?.method === 'DELETE')).toBe(false);
    expect(screen.getByText('Mascotas')).toBeInTheDocument();
  });

  it('confirmar la baja manda el DELETE de esa categoría (AC-14)', async () => {
    simular();
    const usuario = userEvent.setup();
    montar(<Categorias />);
    await screen.findByRole('table');

    await usuario.click(within(filaDe('Mascotas')).getByRole('button', { name: /dar de baja/i }));
    await usuario.click(
      within(screen.getByRole('alertdialog')).getByRole('button', { name: 'Eliminar' }),
    );

    await waitFor(() => {
      const borrado = fetchSimulado.mock.calls.find(([, o]) => o?.method === 'DELETE');
      expect(borrado![0]).toBe('/api/categorias/50');
    });
  });

  it('muestra el motivo cuando el nombre ya existe', async () => {
    simular(() => respuesta(409, { detail: 'Ya tenés una categoría con ese nombre y tipo.' }));
    const usuario = userEvent.setup();
    montar(<Categorias />);
    await screen.findByRole('table');

    await usuario.type(screen.getByLabelText(/nombre de la categoría nueva/i), 'Mascotas');
    await usuario.click(screen.getByRole('button', { name: /crear categoría/i }));

    expect(await screen.findByRole('alert')).toHaveTextContent(/ya tenés una categoría/i);
  });

  it('explica qué implica dar de baja, para que no se confunda con borrar (AC-14)', async () => {
    simular();
    montar(<Categorias />);
    await screen.findByRole('table');

    expect(screen.getByText(/conservan su nombre y siguen sumando/i)).toBeInTheDocument();
  });
});

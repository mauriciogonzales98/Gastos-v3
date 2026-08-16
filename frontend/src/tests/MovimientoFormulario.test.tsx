import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest';
import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { montar, respuesta } from './utilidades';
import MovimientoFormulario from '../paginas/MovimientoFormulario';

const MONEDAS = [
  { codigo: 'ARS', nombreParaMostrar: 'Peso argentino', decimales: 2, esPredeterminada: true },
  { codigo: 'USD', nombreParaMostrar: 'Dólar estadounidense', decimales: 2, esPredeterminada: false },
];

const COMIDA_ACTIVA = { id: 1, nombre: 'Comida', tipo: 'gasto', esDelSistema: true, activa: true };

const GASTOS = [
  { id: 1, nombre: 'Comida', tipo: 'gasto', esDelSistema: true, activa: true },
  { id: 2, nombre: 'Transporte', tipo: 'gasto', esDelSistema: true, activa: true },
];

const INGRESOS = [{ id: 8, nombre: 'Sueldo', tipo: 'ingreso', esDelSistema: true, activa: true }];

const fetchSimulado = vi.fn();

/** Responde los catálogos y deja que cada test decida qué contesta el POST. */
function simularCatalogos(alGuardar: () => Response = () => respuesta(201, {})) {
  fetchSimulado.mockImplementation((ruta: string, opciones?: RequestInit) => {
    if (ruta === '/api/monedas') return Promise.resolve(respuesta(200, MONEDAS));
    if (ruta.startsWith('/api/categorias?tipo=gasto')) return Promise.resolve(respuesta(200, GASTOS));
    if (ruta.startsWith('/api/categorias?tipo=ingreso')) return Promise.resolve(respuesta(200, INGRESOS));
    if (ruta === '/api/movimientos' && opciones?.method === 'POST') return Promise.resolve(alGuardar());
    return Promise.resolve(respuesta(404, {}));
  });
}

beforeEach(() => {
  fetchSimulado.mockReset();
  vi.stubGlobal('fetch', fetchSimulado);
});

afterEach(() => vi.unstubAllGlobals());

/** Espera a que los catálogos carguen y el formulario se muestre. */
async function esperarFormulario() {
  return screen.findByLabelText(/^Monto/);
}

describe('MovimientoFormulario', () => {
  it('viene con gasto, la moneda predeterminada y la fecha de hoy (FR-044, AC-38, AC-17)', async () => {
    simularCatalogos();
    montar(<MovimientoFormulario />);
    await esperarFormulario();

    // Dos botones excluyentes: aria-pressed comunica cuál está elegido (FR-044).
    expect(screen.getByRole('button', { name: 'Gasto' })).toHaveAttribute('aria-pressed', 'true');
    expect(screen.getByRole('button', { name: 'Ingreso' })).toHaveAttribute('aria-pressed', 'false');
    expect(screen.getByLabelText('Moneda')).toHaveValue('ARS');
    const hoy = new Date();
    const esperada = `${hoy.getFullYear()}-${String(hoy.getMonth() + 1).padStart(2, '0')}-${String(hoy.getDate()).padStart(2, '0')}`;
    expect(screen.getByLabelText(/^Fecha/)).toHaveValue(esperada);
  });

  it('cambiar el tipo repuebla el selector de categoría (FR-044, AC-10)', async () => {
    simularCatalogos();
    const usuario = userEvent.setup();
    montar(<MovimientoFormulario />);
    await esperarFormulario();

    expect(await screen.findByRole('option', { name: 'Comida' })).toBeInTheDocument();
    expect(screen.queryByRole('option', { name: 'Sueldo' })).not.toBeInTheDocument();

    await usuario.click(screen.getByRole('button', { name: 'Ingreso' }));

    expect(await screen.findByRole('option', { name: 'Sueldo' })).toBeInTheDocument();
    expect(screen.queryByRole('option', { name: 'Comida' })).not.toBeInTheDocument();
  });

  it('con monto y categoría alcanza para guardar (SC-004)', async () => {
    simularCatalogos();
    const usuario = userEvent.setup();
    montar(<MovimientoFormulario />);
    await esperarFormulario();

    await usuario.type(screen.getByLabelText(/^Monto/), '1234,56');
    await usuario.selectOptions(await screen.findByLabelText(/^Categoría/), '1');
    await usuario.click(screen.getByRole('button', { name: /^registrar$/i }));

    await waitFor(() => {
      const post = fetchSimulado.mock.calls.find(([, o]) => o?.method === 'POST');
      expect(post).toBeTruthy();
      const cuerpo = JSON.parse(post![1].body);
      // El monto viaja como decimal con punto, sin separadores de miles (FR-062).
      expect(cuerpo.monto).toBe('1234.56');
      expect(cuerpo.categoriaId).toBe(1);
      expect(cuerpo.tipo).toBe('gasto');
      expect(cuerpo.monedaCodigo).toBe('ARS');
    });
  });

  it('muestra el separador de miles al tipear montos grandes (FR-062)', async () => {
    simularCatalogos();
    const usuario = userEvent.setup();
    montar(<MovimientoFormulario />);
    const campo = await esperarFormulario();

    await usuario.type(campo, '1234567');

    expect(campo).toHaveValue('1.234.567');
  });

  it('tras guardar confirma y deja el formulario listo para otro (FR-052)', async () => {
    simularCatalogos();
    const usuario = userEvent.setup();
    montar(<MovimientoFormulario />);
    await esperarFormulario();

    await usuario.type(screen.getByLabelText(/^Monto/), '500');
    await usuario.selectOptions(await screen.findByLabelText(/^Categoría/), '1');
    await usuario.type(screen.getByLabelText('Nota (opcional)'), 'almuerzo');
    await usuario.click(screen.getByRole('button', { name: /^registrar$/i }));

    expect(await screen.findByRole('status')).toHaveTextContent('Movimiento guardado.');

    // Monto y nota se vacían; el resto conserva lo último usado.
    expect(screen.getByLabelText(/^Monto/)).toHaveValue('');
    expect(screen.getByLabelText('Nota (opcional)')).toHaveValue('');
    expect(screen.getByLabelText(/^Categoría/)).toHaveValue('1');
    expect(screen.getByLabelText('Moneda')).toHaveValue('ARS');
  });

  it('muestra el motivo que devuelve el servidor al rechazar (FR-022)', async () => {
    simularCatalogos(() => respuesta(400, { detail: 'El monto debe ser mayor a cero.' }));
    const usuario = userEvent.setup();
    montar(<MovimientoFormulario />);
    await esperarFormulario();

    await usuario.type(screen.getByLabelText(/^Monto/), '1');
    await usuario.selectOptions(await screen.findByLabelText(/^Categoría/), '1');
    await usuario.click(screen.getByRole('button', { name: /^registrar$/i }));

    expect(await screen.findByRole('alert')).toHaveTextContent('El monto debe ser mayor a cero.');
  });

  it('no envía si falta la categoría, y lo dice (AC-40, FR-022)', async () => {
    simularCatalogos();
    const usuario = userEvent.setup();
    montar(<MovimientoFormulario />);
    await esperarFormulario();

    await usuario.type(screen.getByLabelText(/^Monto/), '500');
    await usuario.click(screen.getByRole('button', { name: /^registrar$/i }));

    expect(fetchSimulado.mock.calls.some(([, o]) => o?.method === 'POST')).toBe(false);
    // No alcanza con que no envíe: tiene que decir por qué. Sin esta línea, un formulario
    // que se queda mudo pasaba el test.
    expect(screen.getByRole('alert')).toHaveTextContent(/categoría/i);
  });

  it('marca la nota de más de 120 caracteres y no envía (AC-52)', async () => {
    simularCatalogos();
    const usuario = userEvent.setup();
    montar(<MovimientoFormulario />);
    await esperarFormulario();

    await usuario.type(screen.getByLabelText(/^Monto/), '500');
    await usuario.selectOptions(await screen.findByLabelText(/^Categoría/), '1');
    await usuario.type(screen.getByLabelText('Nota (opcional)'), 'a'.repeat(121));
    await usuario.click(screen.getByRole('button', { name: /^registrar$/i }));

    expect(screen.getByRole('alert')).toHaveTextContent(/120 caracteres/);
    expect(fetchSimulado.mock.calls.some(([, o]) => o?.method === 'POST')).toBe(false);
  });

  it('el selector de moneda ofrece el catálogo por su nombre para mostrar (FR-026)', async () => {
    simularCatalogos();
    montar(<MovimientoFormulario />);
    await esperarFormulario();

    expect(screen.getByRole('option', { name: 'Peso argentino' })).toBeInTheDocument();
    expect(screen.getByRole('option', { name: 'Dólar estadounidense' })).toBeInTheDocument();
  });
});

describe('MovimientoFormulario — motivo del rechazo en el cliente (FR-022, FR-052)', () => {
  it('con el monto vacío indica el motivo junto al campo', async () => {
    simularCatalogos();
    const usuario = userEvent.setup();
    montar(<MovimientoFormulario />);
    await esperarFormulario();

    await usuario.selectOptions(await screen.findByLabelText(/^Categoría/), '1');
    await usuario.click(screen.getByRole('button', { name: /^registrar$/i }));

    expect(screen.getByLabelText(/^Monto/)).toHaveAttribute('aria-invalid', 'true');
    expect(screen.getByRole('alert')).toHaveTextContent(/monto/i);
  });

  it('sin categoría indica el motivo junto al selector (AC-40)', async () => {
    simularCatalogos();
    const usuario = userEvent.setup();
    montar(<MovimientoFormulario />);
    await esperarFormulario();

    await usuario.type(screen.getByLabelText(/^Monto/), '500');
    await usuario.click(screen.getByRole('button', { name: /^registrar$/i }));

    expect(screen.getByLabelText(/^Categoría/)).toHaveAttribute('aria-invalid', 'true');
    expect(screen.getByRole('alert')).toHaveTextContent(/categoría/i);
  });

  it('con monto y categoría inválidos a la vez, indica ambos motivos (FR-052)', async () => {
    simularCatalogos();
    const usuario = userEvent.setup();
    montar(<MovimientoFormulario />);
    await esperarFormulario();

    await usuario.click(screen.getByRole('button', { name: /^registrar$/i }));

    expect(screen.getAllByRole('alert')).toHaveLength(2);
  });
});

describe('MovimientoFormulario — edición (FR-020, FR-049)', () => {
  const MASCOTAS_DE_BAJA = { id: 99, nombre: 'Mascotas', tipo: 'gasto', esDelSistema: false, activa: false };

  function simularEdicion(categoriaDelMovimiento = COMIDA_ACTIVA) {
    fetchSimulado.mockImplementation((ruta: string, opciones?: RequestInit) => {
      if (ruta === '/api/monedas') return Promise.resolve(respuesta(200, MONEDAS));
      if (ruta.startsWith('/api/categorias?tipo=gasto')) return Promise.resolve(respuesta(200, GASTOS));
      if (ruta.startsWith('/api/categorias?tipo=ingreso')) return Promise.resolve(respuesta(200, INGRESOS));
      if (ruta === '/api/movimientos/7' && !opciones?.method) {
        return Promise.resolve(
          respuesta(200, {
            id: 7, tipo: 'gasto', monto: '1234.56', moneda: MONEDAS[0],
            categoria: categoriaDelMovimiento, fecha: '2026-08-10', nota: 'original',
          }),
        );
      }
      if (ruta === '/api/movimientos/7' && opciones?.method === 'PUT') {
        return Promise.resolve(respuesta(200, {}));
      }
      return Promise.resolve(respuesta(404, {}));
    });
  }

  it('precarga los valores del movimiento y no deja cambiar el tipo (FR-020, FR-044)', async () => {
    simularEdicion();
    montar(<MovimientoFormulario />, { ruta: '/movimientos/7/editar', patron: '/movimientos/:id/editar' });

    expect(await screen.findByLabelText(/^Monto/)).toHaveValue('1.234,56');
    expect(screen.getByLabelText('Nota (opcional)')).toHaveValue('original');
    expect(screen.getByLabelText(/^Fecha/)).toHaveValue('2026-08-10');
    expect(screen.getByRole('button', { name: 'Gasto' })).toBeDisabled();
    expect(screen.getByRole('button', { name: 'Ingreso' })).toBeDisabled();
  });

  it('muestra la categoría vigente aunque esté dada de baja, marcada como tal (FR-049)', async () => {
    simularEdicion(MASCOTAS_DE_BAJA);
    montar(<MovimientoFormulario />, { ruta: '/movimientos/7/editar', patron: '/movimientos/:id/editar' });

    // Sin esto el selector no podría representar el valor actual y el movimiento quedaría
    // inutilizable, en contra de FR-020.
    expect(await screen.findByRole('option', { name: /Mascotas \(dada de baja\)/ })).toBeInTheDocument();
    expect(screen.getByLabelText(/^Categoría/)).toHaveValue('99');
  });

  it('guarda con PUT y sin el tipo en el cuerpo (FR-044)', async () => {
    simularEdicion();
    const usuario = userEvent.setup();
    montar(<MovimientoFormulario />, { ruta: '/movimientos/7/editar', patron: '/movimientos/:id/editar' });
    await screen.findByLabelText(/^Monto/);

    await usuario.click(screen.getByRole('button', { name: /guardar cambios/i }));

    await waitFor(() => {
      const put = fetchSimulado.mock.calls.find(([, o]) => o?.method === 'PUT');
      expect(put).toBeTruthy();
      expect(put![0]).toBe('/api/movimientos/7');
      expect(JSON.parse(put![1].body)).not.toHaveProperty('tipo');
    });
  });
});

describe('MovimientoFormulario — teclado (AC-55, FR-048)', () => {
  it('se completa y se envía usando únicamente el teclado', async () => {
    simularCatalogos();
    const usuario = userEvent.setup();
    montar(<MovimientoFormulario />);
    await esperarFormulario();

    // Recorrido real: se llega a cada control tabulando, sin tocar el mouse.
    const monto = screen.getByLabelText(/^Monto/);
    monto.focus();
    await usuario.keyboard('1234,56');

    await usuario.tab();
    await usuario.selectOptions(document.activeElement as HTMLSelectElement, '1');

    // Se tabula hasta el botón de envío en vez de fijar cuántos saltos hacen falta: lo que
    // AC-55 exige es que se llegue, no que esté a una distancia concreta.
    const enviar = screen.getByRole('button', { name: /^registrar$/i });
    for (let i = 0; i < 10 && document.activeElement !== enviar; i++) {
      await usuario.tab();
    }
    expect(document.activeElement).toBe(enviar);

    await usuario.keyboard('{Enter}');

    await waitFor(() => {
      const post = fetchSimulado.mock.calls.find(([, o]) => o?.method === 'POST');
      expect(post).toBeTruthy();
      expect(JSON.parse(post![1].body).monto).toBe('1234.56');
    });
  });

  it('ningún control queda fuera del recorrido de tabulación', async () => {
    simularCatalogos();
    montar(<MovimientoFormulario />);
    await esperarFormulario();

    // tabindex negativo sacaría un control del recorrido, que es justo lo que AC-55 prohíbe.
    const interactivos = document.querySelectorAll('input, select, button, [href]');
    expect(interactivos.length).toBeGreaterThan(5);
    interactivos.forEach((el) => {
      expect(el.getAttribute('tabindex')).not.toBe('-1');
    });
  });
});

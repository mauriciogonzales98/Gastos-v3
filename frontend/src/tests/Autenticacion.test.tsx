import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest';
import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { montar, respuesta } from './utilidades';
import Login from '../paginas/Login';
import Registro from '../paginas/Registro';

const fetchSimulado = vi.fn();

beforeEach(() => {
  fetchSimulado.mockReset();
  vi.stubGlobal('fetch', fetchSimulado);
});

afterEach(() => vi.unstubAllGlobals());

describe('Login', () => {
  it('tiene una etiqueta asociada a cada campo (FR-048)', () => {
    montar(<Login />);
    expect(screen.getByLabelText(/^Email/)).toBeInTheDocument();
    expect(screen.getByLabelText(/^Contraseña/)).toBeInTheDocument();
  });

  it('se completa y envía únicamente con el teclado (AC-55)', async () => {
    fetchSimulado.mockResolvedValue(respuesta(200, { id: 1, email: 'ana@ejemplo.com' }));
    const usuario = userEvent.setup();
    montar(<Login />);

    await usuario.tab();
    await usuario.keyboard('ana@ejemplo.com');
    await usuario.tab();
    await usuario.keyboard('abcdefgh');
    await usuario.tab();
    await usuario.keyboard('{Enter}');

    await waitFor(() => expect(fetchSimulado).toHaveBeenCalledOnce());
    const [ruta, opciones] = fetchSimulado.mock.calls[0];
    expect(ruta).toBe('/api/auth/login');
    expect(JSON.parse(opciones.body)).toEqual({
      email: 'ana@ejemplo.com',
      contrasena: 'abcdefgh',
    });
  });

  it('muestra el motivo del rechazo tal como lo manda el servidor (FR-043)', async () => {
    fetchSimulado.mockResolvedValue(
      respuesta(401, { detail: 'El email o la contraseña no son correctos.' }),
    );
    const usuario = userEvent.setup();
    montar(<Login />);

    await usuario.type(screen.getByLabelText(/^Email/), 'ana@ejemplo.com');
    await usuario.type(screen.getByLabelText(/^Contraseña/), 'malaClave');
    await usuario.click(screen.getByRole('button', { name: /ingresar/i }));

    // El mensaje llega por role=alert, así que un lector de pantalla lo anuncia.
    expect(await screen.findByRole('alert')).toHaveTextContent(
      'El email o la contraseña no son correctos.',
    );
  });

  it('manda la zona horaria del cliente en cada petición (FR-039)', async () => {
    fetchSimulado.mockResolvedValue(respuesta(200, { id: 1, email: 'a@b.com' }));
    const usuario = userEvent.setup();
    montar(<Login />);

    await usuario.type(screen.getByLabelText(/^Email/), 'a@b.com');
    await usuario.type(screen.getByLabelText(/^Contraseña/), 'abcdefgh');
    await usuario.click(screen.getByRole('button', { name: /ingresar/i }));

    await waitFor(() => expect(fetchSimulado).toHaveBeenCalled());
    const opciones = fetchSimulado.mock.calls[0][1];
    expect(opciones.headers['X-Client-Timezone']).toBeTruthy();
    // Sin credentials la cookie de sesión no viajaría (FR-003).
    expect(opciones.credentials).toBe('include');
  });
});

describe('Registro', () => {
  it('muestra la regla de contraseña antes de que se incumpla (FR-037)', () => {
    montar(<Registro />);
    expect(screen.getByText(/entre 8 y 128 caracteres/i)).toBeInTheDocument();
  });

  it('marca como inválida una contraseña de 7 caracteres y bloquea el envío', async () => {
    const usuario = userEvent.setup();
    montar(<Registro />);

    await usuario.type(screen.getByLabelText(/^Email/), 'ana@ejemplo.com');
    await usuario.type(screen.getByLabelText(/^Contraseña/), 'abcdefg');

    expect(screen.getByLabelText(/^Contraseña/)).toHaveAttribute('aria-invalid', 'true');
    expect(screen.getByRole('button', { name: /crear cuenta/i })).toBeDisabled();
    expect(fetchSimulado).not.toHaveBeenCalled();
  });

  it('acepta 8 caracteres sin mayúsculas ni dígitos (FR-037)', async () => {
    const usuario = userEvent.setup();
    montar(<Registro />);

    await usuario.type(screen.getByLabelText(/^Contraseña/), 'abcdefgh');

    expect(screen.getByLabelText(/^Contraseña/)).not.toHaveAttribute('aria-invalid');
  });

  it('muestra el motivo cuando el email ya está registrado (AC-02)', async () => {
    fetchSimulado.mockResolvedValue(respuesta(409, { detail: 'Ya existe una cuenta con ese email.' }));
    const usuario = userEvent.setup();
    montar(<Registro />);

    await usuario.type(screen.getByLabelText(/^Email/), 'ana@ejemplo.com');
    await usuario.type(screen.getByLabelText(/^Contraseña/), 'abcdefgh');
    await usuario.click(screen.getByRole('button', { name: /crear cuenta/i }));

    expect(await screen.findByRole('alert')).toHaveTextContent('Ya existe una cuenta con ese email.');
  });
});

describe('Fallas de comunicación (FR-054)', () => {
  it('distingue el servidor caído de un rechazo de credenciales', async () => {
    // fetch rechaza cuando la petición no llega a completarse: servidor apagado o sin red.
    fetchSimulado.mockRejectedValue(new TypeError('Failed to fetch'));
    const usuario = userEvent.setup();
    montar(<Login />);

    await usuario.type(screen.getByLabelText(/^Email/), 'ana@ejemplo.com');
    await usuario.type(screen.getByLabelText(/^Contraseña/), 'abcdefgh');
    await usuario.click(screen.getByRole('button', { name: /ingresar/i }));

    const aviso = await screen.findByRole('alert');
    expect(aviso).toHaveTextContent(/no se pudo contactar al servidor/i);
    // El mensaje de credenciales sería engañoso acá: no se llegó a verificar nada.
    expect(aviso).not.toHaveTextContent(/contraseña no son correctos/i);
    // Reintentar es la acción útil cuando el problema no está en lo que se escribió.
    expect(screen.getByRole('button', { name: /reintentar/i })).toBeInTheDocument();
  });

  it('ante un rechazo de credenciales no ofrece reintentar', async () => {
    fetchSimulado.mockResolvedValue(
      respuesta(401, { detail: 'El email o la contraseña no son correctos.' }),
    );
    const usuario = userEvent.setup();
    montar(<Login />);

    await usuario.type(screen.getByLabelText(/^Email/), 'ana@ejemplo.com');
    await usuario.type(screen.getByLabelText(/^Contraseña/), 'malaClave');
    await usuario.click(screen.getByRole('button', { name: /ingresar/i }));

    expect(await screen.findByRole('alert')).toHaveTextContent(/no son correctos/i);
    // Reintentar lo mismo daría el mismo resultado: lo que hay que hacer es corregir.
    expect(screen.queryByRole('button', { name: /reintentar/i })).not.toBeInTheDocument();
  });

  it('un 503 se trata como servidor no disponible, no como rechazo', async () => {
    fetchSimulado.mockResolvedValue(respuesta(503, { detail: 'Base de datos no disponible' }));
    const usuario = userEvent.setup();
    montar(<Login />);

    await usuario.type(screen.getByLabelText(/^Email/), 'ana@ejemplo.com');
    await usuario.type(screen.getByLabelText(/^Contraseña/), 'abcdefgh');
    await usuario.click(screen.getByRole('button', { name: /ingresar/i }));

    expect(await screen.findByRole('alert')).toHaveTextContent(/no se pudo contactar al servidor/i);
  });
});

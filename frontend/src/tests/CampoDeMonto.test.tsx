import { describe, it, expect, vi } from 'vitest';
import { useState } from 'react';
import { screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { montar } from './utilidades';
import CampoDeMonto from '../componentes/CampoDeMonto';
import { aDecimalDeApi } from '../comun/formatoDeMonto';

/** Envoltorio con estado, para probar el campo como lo usa el formulario. */
function CampoConEstado({ decimales = 2 }: { decimales?: number }) {
  const [valor, setValor] = useState('');
  return (
    <>
      <CampoDeMonto valor={valor} alCambiar={setValor} decimales={decimales} />
      <output data-testid="api">{aDecimalDeApi(valor) ?? ''}</output>
    </>
  );
}

describe('CampoDeMonto', () => {
  it('tiene etiqueta asociada (FR-048)', () => {
    montar(<CampoConEstado />);
    expect(screen.getByLabelText(/^Monto/)).toBeInTheDocument();
  });

  it('no es type=number, porque no podría mostrar separadores de miles', () => {
    montar(<CampoConEstado />);
    const campo = screen.getByLabelText(/^Monto/);
    expect(campo).toHaveAttribute('type', 'text');
    // inputMode decimal: en el teléfono abre igual el pad numérico (FR-065).
    expect(campo).toHaveAttribute('inputmode', 'decimal');
  });

  it('muestra el separador de miles a medida que se escribe (FR-062)', async () => {
    const usuario = userEvent.setup();
    montar(<CampoConEstado />);
    const campo = screen.getByLabelText(/^Monto/);

    await usuario.type(campo, '1234567');

    expect(campo).toHaveValue('1.234.567');
  });

  it('la tecla punto del pad numérico escribe una coma decimal (FR-062)', async () => {
    const usuario = userEvent.setup();
    montar(<CampoConEstado />);
    const campo = screen.getByLabelText(/^Monto/);

    await usuario.type(campo, '1234.56');

    expect(campo).toHaveValue('1.234,56');
  });

  it('emite el monto como decimal con punto, que es como lo espera la API', async () => {
    const usuario = userEvent.setup();
    montar(<CampoConEstado />);

    await usuario.type(screen.getByLabelText(/^Monto/), '1234567,89');

    expect(screen.getByTestId('api')).toHaveTextContent('1234567.89');
  });

  it('en una moneda sin centavos bloquea el separador decimal (SC-008)', async () => {
    // Se bloquea la tecla en vez de descartar la coma después: si se la dejara pasar, los
    // dígitos siguientes se promoverían a enteros y el monto cambiaría de magnitud.
    const usuario = userEvent.setup();
    montar(<CampoConEstado decimales={0} />);
    const campo = screen.getByLabelText(/^Monto/);

    await usuario.type(campo, '1234');
    await usuario.type(campo, ',');
    await usuario.type(campo, '.');

    expect(campo).toHaveValue('1.234');
  });

  it('recorta los decimales al máximo de la moneda', async () => {
    const usuario = userEvent.setup();
    montar(<CampoConEstado />);
    const campo = screen.getByLabelText(/^Monto/);

    await usuario.type(campo, '10,999');

    expect(campo).toHaveValue('10,99');
  });

  it('anuncia el error por role=alert y marca el campo como inválido', () => {
    montar(
      <CampoDeMonto valor="0" alCambiar={vi.fn()} decimales={2} error="El monto debe ser mayor a cero." />,
    );

    expect(screen.getByRole('alert')).toHaveTextContent('El monto debe ser mayor a cero.');
    expect(screen.getByLabelText(/^Monto/)).toHaveAttribute('aria-invalid', 'true');
  });
});

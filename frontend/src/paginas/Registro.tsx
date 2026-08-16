import { useState } from 'react';
import { Link, useNavigate } from 'react-router';
import { useRegistro, useLogin } from '../api/auth';
import CampoDeTexto from '../componentes/CampoDeTexto';

/** Regla de FR-037, visible antes de que la persona la incumpla. */
const AYUDA_CONTRASENA = 'Entre 8 y 128 caracteres. No pedimos mayúsculas ni símbolos.';

export default function Registro() {
  const [email, setEmail] = useState('');
  const [contrasena, setContrasena] = useState('');
  const navegar = useNavigate();
  const registro = useRegistro();
  const login = useLogin();

  const largoInvalido = contrasena.length > 0 && (contrasena.length < 8 || contrasena.length > 128);

  return (
    <main style={{ maxWidth: 380, margin: '0 auto', padding: 'calc(var(--espacio) * 3)' }}>
      <h1>Crear cuenta</h1>
      <form
        onSubmit={(e) => {
          e.preventDefault();
          registro.mutate(
            { email, contrasena },
            // Tras el alta se inicia sesión y se entra, sin pedir las credenciales de nuevo.
            { onSuccess: () => login.mutate({ email, contrasena }, { onSuccess: () => navegar('/') }) },
          );
        }}
      >
        <CampoDeTexto
          etiqueta="Email"
          tipo="email"
          valor={email}
          alCambiar={setEmail}
          autoComplete="username"
          maxLength={254}
          required
        />
        <CampoDeTexto
          etiqueta="Contraseña"
          tipo="password"
          valor={contrasena}
          alCambiar={setContrasena}
          autoComplete="new-password"
          required
          error={largoInvalido ? AYUDA_CONTRASENA : undefined}
        />
        {!largoInvalido && <p style={{ color: 'var(--texto-suave)' }}>{AYUDA_CONTRASENA}</p>}

        {registro.isError && (
          <p role="alert" style={{ color: 'var(--peligro)' }}>
            {registro.error.message}
          </p>
        )}

        <button type="submit" disabled={registro.isPending || largoInvalido}>
          {registro.isPending ? 'Creando…' : 'Crear cuenta'}
        </button>
      </form>
      <p>
        ¿Ya tenés cuenta? <Link to="/login">Ingresá</Link>
      </p>
    </main>
  );
}

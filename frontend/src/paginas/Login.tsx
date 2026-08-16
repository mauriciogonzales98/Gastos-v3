import { useState } from 'react';
import { Link, useNavigate } from 'react-router';
import { useLogin } from '../api/auth';
import CampoDeTexto from '../componentes/CampoDeTexto';

export default function Login() {
  const [email, setEmail] = useState('');
  const [contrasena, setContrasena] = useState('');
  const navegar = useNavigate();
  const login = useLogin();

  return (
    <main style={{ maxWidth: 380, margin: '0 auto', padding: 'calc(var(--espacio) * 3)' }}>
      <h1>Iniciar sesión</h1>
      <form
        onSubmit={(e) => {
          e.preventDefault();
          // FR-060: tras autenticar se aterriza en la pantalla principal.
          login.mutate({ email, contrasena }, { onSuccess: () => navegar('/') });
        }}
      >
        <CampoDeTexto
          etiqueta="Email"
          tipo="email"
          valor={email}
          alCambiar={setEmail}
          autoComplete="username"
          required
        />
        <CampoDeTexto
          etiqueta="Contraseña"
          tipo="password"
          valor={contrasena}
          alCambiar={setContrasena}
          autoComplete="current-password"
          required
        />

        {/* FR-043: motivo único, que no distingue email inexistente de contraseña errada. */}
        {login.isError && (
          <p role="alert" style={{ color: 'var(--peligro)' }}>
            {login.error.message}
          </p>
        )}

        <button type="submit" disabled={login.isPending}>
          {login.isPending ? 'Ingresando…' : 'Ingresar'}
        </button>
      </form>
      <p>
        ¿No tenés cuenta? <Link to="/registro">Creá una</Link>
      </p>
    </main>
  );
}

import { useState } from 'react';
import { Link, useNavigate } from 'react-router';
import { useLogin } from '../api/auth';
import CampoDeTexto from '../componentes/CampoDeTexto';
import { ErrorDeComunicacion } from '../api/cliente';

export default function Login() {
  const [email, setEmail] = useState('');
  const [contrasena, setContrasena] = useState('');
  const navegar = useNavigate();
  const login = useLogin();

  return (
    <main className="acceso">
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
          <div role="alert">
            <p className="aviso--error">{login.error.message}</p>
            {/* FR-054: si el servidor no está, reintentar es la acción útil; si rechazó
                los datos, lo que hay que hacer es corregirlos. */}
            {login.error instanceof ErrorDeComunicacion && (
              <button type="button" className="boton--chico" onClick={() => login.reset()}>
                Reintentar
              </button>
            )}
          </div>
        )}

        <button type="submit" className="boton--primario" disabled={login.isPending}>
          {login.isPending ? 'Ingresando…' : 'Ingresar'}
        </button>
      </form>
      <p>
        ¿No tenés cuenta? <Link to="/registro">Creá una</Link>
      </p>
    </main>
  );
}

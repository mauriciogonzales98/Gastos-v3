import { useState } from 'react';
import { Link, useNavigate } from 'react-router';
import { useRegistro, useLogin } from '../api/auth';
import CampoDeTexto from '../componentes/CampoDeTexto';
import { ErrorDeComunicacion } from '../api/cliente';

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
    <main className="acceso">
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
        {!largoInvalido && <p className="campo__ayuda">{AYUDA_CONTRASENA}</p>}

        {registro.isError && (
          <div role="alert">
            <p className="aviso--error">{registro.error.message}</p>
            {/* FR-054: si el servidor no está, reintentar es la acción útil; si rechazó
                los datos, lo que hay que hacer es corregirlos. */}
            {registro.error instanceof ErrorDeComunicacion && (
              <button type="button" className="boton--chico" onClick={() => registro.reset()}>
                Reintentar
              </button>
            )}
          </div>
        )}

        <button type="submit" className="boton--primario" disabled={registro.isPending || largoInvalido}>
          {registro.isPending ? 'Creando…' : 'Crear cuenta'}
        </button>
      </form>
      <p>
        ¿Ya tenés cuenta? <Link to="/login">Ingresá</Link>
      </p>
    </main>
  );
}

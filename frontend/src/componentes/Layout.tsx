import type { ReactNode } from 'react';
import { NavLink } from 'react-router';

/**
 * Estructura de las pantallas autenticadas: barra lateral fija a la izquierda y contenido
 * a la derecha.
 *
 * Las cuatro secciones y el cierre de sesión están siempre visibles, que es lo que exige
 * FR-060. En pantalla angosta la barra pasa arriba y se desplaza en horizontal, sin
 * esconderse detrás de un menú: un elemento oculto deja de ser alcanzable de un vistazo.
 */
const SECCIONES = [
  { a: '/', texto: 'Principal' },
  { a: '/movimientos', texto: 'Movimientos' },
  { a: '/resumen', texto: 'Resumen' },
  { a: '/categorias', texto: 'Categorías' },
] as const;

export default function Layout({
  children,
  alCerrarSesion,
}: {
  children: ReactNode;
  alCerrarSesion: () => void;
}) {
  return (
    <div className="app">
      <div className="barra">
        <div className="barra__marca">Gestión de Gastos</div>

        <nav className="barra__nav" aria-label="Secciones">
          {SECCIONES.map((s) => (
            <NavLink
              key={s.a}
              to={s.a}
              // `end` solo en la raíz: sin eso, "Principal" quedaría activo en toda ruta.
              end={s.a === '/'}
              className={({ isActive }) => `barra__enlace${isActive ? ' activo' : ''}`}
            >
              {s.texto}
            </NavLink>
          ))}
        </nav>

        <div className="barra__pie">
          <button type="button" className="barra__salir" onClick={alCerrarSesion}>
            Cerrar sesión
          </button>
        </div>
      </div>

      <main className="contenido">{children}</main>
    </div>
  );
}

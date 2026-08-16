import type { ReactNode } from 'react';
import { NavLink } from 'react-router';

/**
 * Estructura común de las pantallas autenticadas. La navegación cubre las cinco pantallas
 * más el cierre de sesión, alcanzables desde cualquier lugar (FR-060).
 */
export default function Layout({
  children,
  alCerrarSesion,
}: {
  children: ReactNode;
  alCerrarSesion: () => void;
}) {
  return (
    <div>
      <header
        style={{
          borderBottom: `1px solid var(--borde)`,
          padding: 'var(--espacio)',
          display: 'flex',
          gap: 'calc(var(--espacio) * 2)',
          alignItems: 'center',
          flexWrap: 'wrap',
        }}
      >
        <strong>Gestión de Gastos</strong>
        <nav aria-label="Principal" style={{ display: 'flex', gap: 'var(--espacio)' }}>
          <NavLink to="/">Inicio</NavLink>
          <NavLink to="/movimientos">Movimientos</NavLink>
          <NavLink to="/movimientos/nuevo">Registrar</NavLink>
          <NavLink to="/dashboard">Dashboard</NavLink>
          <NavLink to="/categorias">Categorías</NavLink>
        </nav>
        <button type="button" onClick={alCerrarSesion} style={{ marginLeft: 'auto' }}>
          Cerrar sesión
        </button>
      </header>
      <main style={{ padding: 'calc(var(--espacio) * 2)' }}>{children}</main>
    </div>
  );
}

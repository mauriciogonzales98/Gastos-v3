import { Routes, Route, Navigate, useLocation } from 'react-router';
import type { ReactNode } from 'react';
import { useSesion, useLogout } from './api/auth';
import Layout from './componentes/Layout';
import Login from './paginas/Login';
import Registro from './paginas/Registro';
import MovimientoFormulario from './paginas/MovimientoFormulario';
import Movimientos from './paginas/Movimientos';
import Resumen from './paginas/Resumen';
import Principal from './paginas/Principal';
import Categorias from './paginas/Categorias';

/**
 * Puerta de las pantallas autenticadas (FR-003, AC-05).
 *
 * Ante 401 redirige a login guardando de dónde venía, para poder volver ahí después de
 * autenticarse. La acción pendiente no se ejecuta.
 */
function RutaProtegida({ children }: { children: ReactNode }) {
  const { data: usuario, isPending } = useSesion();
  const ubicacion = useLocation();
  const logout = useLogout();

  if (isPending) {
    return <p aria-live="polite">Cargando…</p>;
  }

  if (!usuario) {
    return <Navigate to="/login" replace state={{ desde: ubicacion }} />;
  }

  return <Layout alCerrarSesion={() => logout.mutate()}>{children}</Layout>;
}

export default function App() {
  return (
    <Routes>
      <Route path="/login" element={<Login />} />
      <Route path="/registro" element={<Registro />} />

      {/* FR-060: la pantalla principal es el destino tras autenticar. */}
      <Route path="/" element={<RutaProtegida><Principal /></RutaProtegida>} />
      <Route path="/movimientos" element={<RutaProtegida><Movimientos /></RutaProtegida>} />
      {/* El alta vive en Principal; la ruta vieja redirige para no dejar enlaces muertos. */}
      <Route path="/movimientos/nuevo" element={<Navigate to="/" replace />} />
      <Route path="/movimientos/:id/editar" element={<RutaProtegida><MovimientoFormulario /></RutaProtegida>} />
      <Route path="/resumen" element={<RutaProtegida><Resumen /></RutaProtegida>} />
      <Route path="/categorias" element={<RutaProtegida><Categorias /></RutaProtegida>} />

      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  );
}

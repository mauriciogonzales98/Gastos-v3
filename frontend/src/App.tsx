import { Routes, Route, Navigate, useLocation } from 'react-router';
import type { ReactNode } from 'react';
import { useSesion, useLogout } from './api/auth';
import Layout from './componentes/Layout';
import Login from './paginas/Login';
import Registro from './paginas/Registro';
import MovimientoFormulario from './paginas/MovimientoFormulario';
import Movimientos from './paginas/Movimientos';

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
      <Route path="/" element={<RutaProtegida><PendienteDeImplementar tarea="T102 — resumen del mes" /></RutaProtegida>} />
      <Route path="/movimientos" element={<RutaProtegida><Movimientos /></RutaProtegida>} />
      <Route path="/movimientos/nuevo" element={<RutaProtegida><MovimientoFormulario /></RutaProtegida>} />
      <Route path="/movimientos/:id/editar" element={<RutaProtegida><MovimientoFormulario /></RutaProtegida>} />
      <Route path="/dashboard" element={<RutaProtegida><PendienteDeImplementar tarea="T100 — dashboard" /></RutaProtegida>} />
      <Route path="/categorias" element={<RutaProtegida><PendienteDeImplementar tarea="T113 — categorías" /></RutaProtegida>} />

      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  );
}

/** Marcador temporal: cada pantalla llega en su fase de tasks.md. */
function PendienteDeImplementar({ tarea }: { tarea: string }) {
  return <p style={{ color: 'var(--texto-suave)' }}>Pendiente: {tarea}.</p>;
}

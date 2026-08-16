import type { ReactNode } from 'react';
import { render } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { MemoryRouter, Routes, Route } from 'react-router';

/**
 * Monta un componente con el router y el cliente de consultas que necesita.
 * Sin reintentos: en los tests, un fallo tiene que fallar de inmediato y no después
 * de dos reintentos silenciosos.
 */
export function montar(
  ui: ReactNode,
  { ruta = '/', patron }: { ruta?: string; patron?: string } = {},
) {
  const cliente = new QueryClient({
    defaultOptions: { queries: { retry: false }, mutations: { retry: false } },
  });

  return render(
    <QueryClientProvider client={cliente}>
      <MemoryRouter initialEntries={[ruta]}>
        {/* Con `patron` el componente se monta dentro de una Route, que es lo que hace que
            useParams vea los segmentos de la URL. */}
        {patron ? <Routes><Route path={patron} element={ui} /></Routes> : ui}
      </MemoryRouter>
    </QueryClientProvider>,
  );
}

/** Respuesta de `fetch` simulada, con el cuerpo y el estado que se le indiquen. */
export function respuesta(estado: number, cuerpo?: unknown): Response {
  return {
    ok: estado >= 200 && estado < 300,
    status: estado,
    json: async () => cuerpo,
  } as Response;
}

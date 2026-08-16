import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { BrowserRouter } from 'react-router';
import App from './App';
import './estilos/tokens.css';

const clienteDeConsultas = new QueryClient({
  defaultOptions: {
    queries: {
      // Un 401 no se reintenta: significa que hay que autenticarse de nuevo (AC-36).
      retry: (intentos, error) => error?.name !== 'ErrorDeSesion' && intentos < 2,
      refetchOnWindowFocus: false,
    },
  },
});

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <QueryClientProvider client={clienteDeConsultas}>
      <BrowserRouter>
        <App />
      </BrowserRouter>
    </QueryClientProvider>
  </StrictMode>,
);

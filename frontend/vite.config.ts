// defineConfig de vitest/config y no de vite: es el que conoce la clave `test`.
import { defineConfig } from 'vitest/config';
import react from '@vitejs/plugin-react';

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    // La API vive en 5157. Mismo sitio en desarrollo (ambos localhost), que es lo que
    // permite la cookie SameSite=Strict de FR-055/FR-056.
    proxy: {
      '/api': { target: 'http://localhost:5157', changeOrigin: false },
      '/health': { target: 'http://localhost:5157', changeOrigin: false },
    },
  },
  test: {
    environment: 'jsdom',
    globals: true,
    setupFiles: ['./src/tests/setup.ts'],
    include: ['src/**/*.{test,spec}.{ts,tsx}'],
  },
});

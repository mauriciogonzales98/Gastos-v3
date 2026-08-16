import '@testing-library/jest-dom/vitest';

/**
 * jsdom no implementa ResizeObserver, y el ResponsiveContainer de Recharts lo usa para
 * medirse. Sin este stub el dashboard entero falla al renderizar, y el test reporta un
 * "no encontré la tabla" que oculta la causa real.
 */
class ResizeObserverSimulado {
  observe() {}
  unobserve() {}
  disconnect() {}
}

globalThis.ResizeObserver ??= ResizeObserverSimulado as unknown as typeof ResizeObserver;

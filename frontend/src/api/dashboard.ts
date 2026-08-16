import { useQuery } from '@tanstack/react-query';
import { pedir } from './cliente';

export type TotalPorCategoria = {
  categoriaId: number;
  categoriaNombre: string;
  monedaCodigo: string;
  /** Decimal con punto; se formatea con los decimales de su moneda (FR-051). */
  total: string;
};

export type BalancePorMoneda = {
  monedaCodigo: string;
  totalIngresos: string;
  totalGastos: string;
  balance: string;
};

export type Dashboard = {
  desde: string;
  hasta: string;
  gastosPorCategoria: TotalPorCategoria[];
  balancePorMoneda: BalancePorMoneda[];
};

export type Resumen = {
  desde: string;
  hasta: string;
  totalesPorMoneda: BalancePorMoneda[];
};

export type FiltrosDashboard = { desde?: string; hasta?: string; monedaCodigo?: string };

export function useDashboard(filtros: FiltrosDashboard) {
  const p = new URLSearchParams();
  if (filtros.desde) p.set('desde', filtros.desde);
  if (filtros.hasta) p.set('hasta', filtros.hasta);
  if (filtros.monedaCodigo) p.set('monedaCodigo', filtros.monedaCodigo);

  return useQuery<Dashboard>({
    queryKey: ['dashboard', filtros],
    queryFn: () => pedir<Dashboard>(`/api/dashboard?${p}`),
  });
}

export function useResumen() {
  return useQuery<Resumen>({
    queryKey: ['resumen'],
    queryFn: () => pedir<Resumen>('/api/resumen'),
  });
}

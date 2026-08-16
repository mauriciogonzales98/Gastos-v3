import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { pedir } from './cliente';

export type Moneda = {
  codigo: string;
  nombreParaMostrar: string;
  decimales: number;
  esPredeterminada: boolean;
};

export type Categoria = {
  id: number;
  nombre: string;
  tipo: 'gasto' | 'ingreso';
  esDelSistema: boolean;
  activa: boolean;
};

/** El catálogo es dato del servidor: el frontend no tiene ninguna lista propia (SC-008). */
export function useMonedas() {
  return useQuery<Moneda[]>({
    queryKey: ['monedas'],
    queryFn: () => pedir<Moneda[]>('/api/monedas'),
    staleTime: 5 * 60 * 1000,
  });
}

/** Solo categorías activas del tipo en curso (FR-010, AC-10). */
export function useCategorias(tipo: 'gasto' | 'ingreso') {
  return useQuery<Categoria[]>({
    queryKey: ['categorias', tipo],
    queryFn: () => pedir<Categoria[]>(`/api/categorias?tipo=${tipo}`),
  });
}

/** Invalida catálogos y todo lo que muestre nombres de categoría. */
function invalidarCategorias(qc: ReturnType<typeof useQueryClient>) {
  qc.invalidateQueries({ queryKey: ['categorias'] });
  qc.invalidateQueries({ queryKey: ['movimientos'] });
  qc.invalidateQueries({ queryKey: ['dashboard'] });
}

export function useCrearCategoria() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (datos: { nombre: string; tipo: 'gasto' | 'ingreso' }) =>
      pedir<Categoria>('/api/categorias', { method: 'POST', body: JSON.stringify(datos) }),
    onSuccess: () => invalidarCategorias(qc),
  });
}

export function useRenombrarCategoria() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: ({ id, nombre }: { id: number; nombre: string }) =>
      pedir<Categoria>(`/api/categorias/${id}`, { method: 'PUT', body: JSON.stringify({ nombre }) }),
    onSuccess: () => invalidarCategorias(qc),
  });
}

/** Baja lógica: los movimientos existentes conservan su nombre y sus totales (AC-14). */
export function useDarDeBajaCategoria() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (id: number) => pedir<void>(`/api/categorias/${id}`, { method: 'DELETE' }),
    onSuccess: () => invalidarCategorias(qc),
  });
}

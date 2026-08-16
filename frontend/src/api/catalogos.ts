import { useQuery } from '@tanstack/react-query';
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

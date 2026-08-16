import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { pedir } from './cliente';
import type { Moneda, Categoria } from './catalogos';

export type Movimiento = {
  id: number;
  tipo: 'gasto' | 'ingreso';
  /** Decimal con punto, tal como lo fija el contrato. */
  monto: string;
  moneda: Moneda;
  categoria: Categoria;
  fecha: string;
  nota: string | null;
};

export type PaginaDeMovimientos = {
  items: Movimiento[];
  pagina: number;
  tamanoPagina: number;
  total: number;
};

export type Filtros = {
  desde?: string;
  hasta?: string;
  categoriaId?: number;
  monedaCodigo?: string;
  pagina: number;
};

function aConsulta(filtros: Filtros): string {
  const p = new URLSearchParams();
  if (filtros.desde) p.set('desde', filtros.desde);
  if (filtros.hasta) p.set('hasta', filtros.hasta);
  if (filtros.categoriaId) p.set('categoriaId', String(filtros.categoriaId));
  if (filtros.monedaCodigo) p.set('monedaCodigo', filtros.monedaCodigo);
  p.set('pagina', String(filtros.pagina));
  return p.toString();
}

export function useMovimientos(filtros: Filtros) {
  return useQuery<PaginaDeMovimientos>({
    // Los filtros forman parte de la clave: cambiar uno pide la página de nuevo.
    queryKey: ['movimientos', filtros],
    queryFn: () => pedir<PaginaDeMovimientos>(`/api/movimientos?${aConsulta(filtros)}`),
  });
}

/**
 * Tras eliminar hay que invalidar también el dashboard y el resumen: los totales dejan de
 * ser válidos en el mismo momento (AC-21).
 */
export function useMovimiento(id: number | undefined) {
  return useQuery<Movimiento>({
    queryKey: ['movimiento', id],
    queryFn: () => pedir<Movimiento>(`/api/movimientos/${id}`),
    enabled: id !== undefined,
  });
}

/** Un mismo formulario para alta y edición: cambia el verbo y la ruta, no la pantalla. */
export function useGuardarMovimiento(id: number | undefined) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (cuerpo: unknown) =>
      pedir<Movimiento>(id ? `/api/movimientos/${id}` : '/api/movimientos', {
        method: id ? 'PUT' : 'POST',
        body: JSON.stringify(cuerpo),
      }),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['movimientos'] });
      qc.invalidateQueries({ queryKey: ['dashboard'] });
      qc.invalidateQueries({ queryKey: ['resumen'] });
    },
  });
}

export function useEliminarMovimiento() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (id: number) => pedir<void>(`/api/movimientos/${id}`, { method: 'DELETE' }),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ['movimientos'] });
      qc.invalidateQueries({ queryKey: ['dashboard'] });
      qc.invalidateQueries({ queryKey: ['resumen'] });
    },
  });
}

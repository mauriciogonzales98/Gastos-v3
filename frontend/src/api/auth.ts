import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { pedir, ErrorDeSesion } from './cliente';

export type Usuario = { id: number; email: string };
export type Credenciales = { email: string; contrasena: string };

/** Sesión activa. Un 401 no es un error a mostrar: significa "no autenticado". */
export function useSesion() {
  return useQuery<Usuario | null>({
    queryKey: ['sesion'],
    queryFn: async () => {
      try {
        return await pedir<Usuario>('/api/auth/me');
      } catch (e) {
        if (e instanceof ErrorDeSesion) return null;
        throw e;
      }
    },
    retry: false,
  });
}

export function useRegistro() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (c: Credenciales) =>
      pedir<Usuario>('/api/auth/registro', { method: 'POST', body: JSON.stringify(c) }),
    onSuccess: () => qc.invalidateQueries({ queryKey: ['sesion'] }),
  });
}

export function useLogin() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (c: Credenciales) =>
      pedir<Usuario>('/api/auth/login', { method: 'POST', body: JSON.stringify(c) }),
    onSuccess: (usuario) => qc.setQueryData(['sesion'], usuario),
  });
}

export function useLogout() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: () => pedir<void>('/api/auth/logout', { method: 'POST' }),
    // Limpia todo el caché: los datos en memoria son del usuario que se fue (Principio I).
    onSuccess: () => {
      qc.setQueryData(['sesion'], null);
      qc.clear();
    },
  });
}

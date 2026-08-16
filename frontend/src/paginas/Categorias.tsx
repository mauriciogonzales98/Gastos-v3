import { useState } from 'react';
import {
  useCategorias,
  useCrearCategoria,
  useRenombrarCategoria,
  useDarDeBajaCategoria,
  type Categoria,
} from '../api/catalogos';
import CampoDeTexto from '../componentes/CampoDeTexto';
import ConfirmarEliminacion from '../componentes/ConfirmarEliminacion';

type Tipo = 'gasto' | 'ingreso';

export default function Categorias() {
  const [tipo, setTipo] = useState<Tipo>('gasto');
  const [nombre, setNombre] = useState('');
  const [editando, setEditando] = useState<{ id: number; nombre: string } | null>(null);
  const [aDarDeBaja, setADarDeBaja] = useState<Categoria | null>(null);

  const categorias = useCategorias(tipo);
  const crear = useCrearCategoria();
  const renombrar = useRenombrarCategoria();
  const darDeBaja = useDarDeBajaCategoria();

  return (
    <>
      <h1>Categorías</h1>

      <fieldset>
        <legend>Tipo</legend>
        {(['gasto', 'ingreso'] as const).map((t) => (
          <label key={t} style={{ marginRight: 'var(--espacio)' }}>
            <input
              type="radio"
              name="tipo"
              checked={tipo === t}
              onChange={() => setTipo(t)}
            />{' '}
            {t === 'gasto' ? 'Gastos' : 'Ingresos'}
          </label>
        ))}
      </fieldset>

      <form
        onSubmit={(e) => {
          e.preventDefault();
          if (!nombre.trim()) return;
          crear.mutate({ nombre: nombre.trim(), tipo }, { onSuccess: () => setNombre('') });
        }}
      >
        <CampoDeTexto
          etiqueta="Nombre de la categoría nueva"
          valor={nombre}
          alCambiar={setNombre}
          maxLength={60}
          error={crear.isError ? crear.error.message : undefined}
        />
        <button type="submit" disabled={crear.isPending || !nombre.trim()}>
          {crear.isPending ? 'Creando…' : 'Crear categoría'}
        </button>
      </form>

      {aDarDeBaja && (
        <ConfirmarEliminacion
          descripcion={`la categoría ${aDarDeBaja.nombre}`}
          enCurso={darDeBaja.isPending}
          alCancelar={() => setADarDeBaja(null)}
          alConfirmar={() =>
            darDeBaja.mutate(aDarDeBaja.id, { onSuccess: () => setADarDeBaja(null) })
          }
        />
      )}

      {categorias.isPending && <p aria-live="polite">Cargando categorías…</p>}

      {categorias.isError && (
        <div role="alert">
          <p>No se pudieron cargar las categorías: {categorias.error.message}</p>
          <button type="button" onClick={() => categorias.refetch()}>
            Reintentar
          </button>
        </div>
      )}

      {categorias.data && (
        <table>
          <caption>Categorías de {tipo === 'gasto' ? 'gastos' : 'ingresos'}</caption>
          <thead>
            <tr>
              <th scope="col">Nombre</th>
              <th scope="col">Origen</th>
              <th scope="col">Acciones</th>
            </tr>
          </thead>
          <tbody>
            {categorias.data.map((c) => (
              <tr key={c.id}>
                <td>
                  {editando?.id === c.id ? (
                    <input
                      aria-label={`Nuevo nombre de ${c.nombre}`}
                      value={editando.nombre}
                      onChange={(e) => setEditando({ id: c.id, nombre: e.target.value })}
                      autoFocus
                    />
                  ) : (
                    c.nombre
                  )}
                </td>
                <td>{c.esDelSistema ? 'Predefinida' : 'Propia'}</td>
                <td>
                  {/*
                    Las predefinidas no se modifican ni se eliminan (AC-11). No se ocultan:
                    se muestran sin acciones, para que se entienda que existen y por qué no
                    se pueden tocar.
                  */}
                  {c.esDelSistema ? (
                    <span style={{ color: 'var(--texto-suave)' }}>No se modifica</span>
                  ) : editando?.id === c.id ? (
                    <>
                      <button
                        type="button"
                        disabled={renombrar.isPending || !editando.nombre.trim()}
                        onClick={() =>
                          renombrar.mutate(
                            { id: c.id, nombre: editando.nombre.trim() },
                            { onSuccess: () => setEditando(null) },
                          )
                        }
                      >
                        Guardar
                      </button>{' '}
                      <button type="button" onClick={() => setEditando(null)}>
                        Cancelar
                      </button>
                    </>
                  ) : (
                    <>
                      <button
                        type="button"
                        onClick={() => setEditando({ id: c.id, nombre: c.nombre })}
                      >
                        Renombrar
                      </button>{' '}
                      <button type="button" onClick={() => setADarDeBaja(c)}>
                        Dar de baja
                      </button>
                    </>
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}

      {renombrar.isError && <p role="alert">{renombrar.error.message}</p>}

      <p style={{ color: 'var(--texto-suave)' }}>
        Dar de baja una categoría deja de ofrecerla al cargar y al filtrar, pero los
        movimientos que la usan conservan su nombre y siguen sumando en el dashboard.
      </p>
    </>
  );
}

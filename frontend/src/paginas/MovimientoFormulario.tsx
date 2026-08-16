import { useEffect, useState } from 'react';
import { useNavigate, useParams } from 'react-router';
import { useMonedas, useCategorias, type Categoria } from '../api/catalogos';
import { useMovimiento, useGuardarMovimiento } from '../api/movimientos';
import { aDecimalDeApi, formatearMonto } from '../comun/formatoDeMonto';
import CampoDeMonto from '../componentes/CampoDeMonto';
import CampoDeTexto from '../componentes/CampoDeTexto';
import SelectorMoneda from '../componentes/SelectorMoneda';
import SelectorCategoria from '../componentes/SelectorCategoria';

type Tipo = 'gasto' | 'ingreso';

const LARGO_MAXIMO_NOTA = 120;

/** Hoy en la zona local, que es la que define la fecha por defecto (FR-016, FR-039). */
function hoyLocal(): string {
  const ahora = new Date();
  const mes = String(ahora.getMonth() + 1).padStart(2, '0');
  const dia = String(ahora.getDate()).padStart(2, '0');
  return `${ahora.getFullYear()}-${mes}-${dia}`;
}

export default function MovimientoFormulario({ compacto = false }: { compacto?: boolean } = {}) {
  const { id } = useParams();
  const idMovimiento = id ? Number(id) : undefined;
  const editando = idMovimiento !== undefined;
  const navegar = useNavigate();

  // FR-044: el tipo viene en "gasto" y determina las categorías que ofrece el selector.
  // Al editar no se puede cambiar: el tipo no está entre los campos editables (FR-020).
  const [tipo, setTipo] = useState<Tipo>('gasto');
  const [monto, setMonto] = useState('');
  const [monedaCodigo, setMonedaCodigo] = useState('');
  const [categoriaId, setCategoriaId] = useState<number | ''>('');
  const [fecha, setFecha] = useState(hoyLocal);
  const [nota, setNota] = useState('');
  const [confirmacion, setConfirmacion] = useState('');

  const monedas = useMonedas();
  const categorias = useCategorias(tipo);
  const existente = useMovimiento(idMovimiento);

  // Al editar, el formulario arranca con lo que el movimiento ya tiene.
  useEffect(() => {
    const m = existente.data;
    if (!m) return;
    setTipo(m.tipo);
    setMonto(formatearMonto(m.monto, m.moneda.decimales));
    setMonedaCodigo(m.moneda.codigo);
    setCategoriaId(m.categoria.id);
    setFecha(m.fecha);
    setNota(m.nota ?? '');
  }, [existente.data]);

  // La moneda por defecto es la predeterminada del catálogo (FR-014, AC-38).
  useEffect(() => {
    if (!monedaCodigo && monedas.data?.length) {
      setMonedaCodigo((monedas.data.find((m) => m.esPredeterminada) ?? monedas.data[0]).codigo);
    }
  }, [monedas.data, monedaCodigo]);

  // Cambiar el tipo invalida la categoría elegida: ya no pertenece al tipo en curso.
  // Al editar el tipo no cambia, así que esto no interfiere con la precarga.
  useEffect(() => {
    if (!editando) setCategoriaId('');
  }, [tipo, editando]);

  const monedaElegida = monedas.data?.find((m) => m.codigo === monedaCodigo);
  const decimales = monedaElegida?.decimales ?? 2;

  const guardar = useGuardarMovimiento(idMovimiento);

  function alGuardarBien() {
    if (editando) {
      // Al editar no hay carga sucesiva: se vuelve al listado, que ya refleja el cambio.
      navegar('/movimientos');
      return;
    }
    // FR-052: confirmación visible y formulario listo para cargar otro. Se vacían monto y
    // nota; tipo, fecha, moneda y categoría conservan lo último usado, que es lo que hace
    // barata la carga sucesiva (SC-004).
    setConfirmacion('Movimiento guardado.');
    setMotivos({});
    setMonto('');
    setNota('');
  }

  // Motivos de rechazo por campo. Se calculan al enviar y no mientras se tipea, para no
  // marcar en rojo un campo que la persona todavía está completando.
  const [motivos, setMotivos] = useState<{ monto?: string; categoria?: string }>({});

  const notaLarga = nota.trim().length > LARGO_MAXIMO_NOTA;
  // `existente` está deshabilitada en el alta, y una consulta deshabilitada queda en
  // isPending indefinidamente: sin acotarla a la edición, el formulario de alta no
  // llegaría a renderizarse nunca.
  const cargando = monedas.isPending || categorias.isPending || (editando && existente.isPending);

  /**
   * FR-049: al editar, la categoría vigente se muestra aunque esté dada de baja, indicada
   * como tal. Sale del propio movimiento y no del catálogo, que solo trae las activas: sin
   * esto, el selector no podría representar el valor actual y el formulario quedaría
   * inutilizable para ese movimiento.
   */
  function categoriasOfrecidas(): Categoria[] {
    const activas = categorias.data ?? [];
    const vigente = existente.data?.categoria;
    if (!vigente || vigente.activa || activas.some((c) => c.id === vigente.id)) {
      return activas;
    }
    return [{ ...vigente, nombre: `${vigente.nombre} (dada de baja)` }, ...activas];
  }

  function enviar(evento: React.FormEvent) {
    evento.preventDefault();
    setConfirmacion('');

    // El enmascarado garantiza que solo entren dígitos y una coma, pero no que haya algo
    // escrito ni que sea mayor a cero: eso se valida acá. El servidor sigue siendo la
    // autoridad (FR-017); esto solo evita un viaje y explica el motivo en el acto.
    const montoDeApi = aDecimalDeApi(monto);
    const nuevos: { monto?: string; categoria?: string } = {};

    if (!montoDeApi) {
      nuevos.monto = 'Ingresá el monto.';
    } else if (Number(montoDeApi) <= 0) {
      nuevos.monto = 'El monto debe ser mayor a cero.';
    }

    if (categoriaId === '') {
      nuevos.categoria = 'Elegí una categoría.';
    }

    setMotivos(nuevos);

    // FR-052: cuando varios campos son inválidos a la vez, se indica el motivo de cada uno.
    if (nuevos.monto || nuevos.categoria || notaLarga) return;

    const cuerpo = {
      monto: montoDeApi!,
      monedaCodigo,
      categoriaId,
      fecha,
      nota: nota.trim() || null,
    };

    // El tipo solo viaja en el alta: al editar no es modificable (FR-020, FR-044).
    guardar.mutate(editando ? cuerpo : { ...cuerpo, tipo }, { onSuccess: alGuardarBien });
  }

  if (cargando) return <p aria-live="polite">Cargando catálogos…</p>;

  return (
    <>
      {!compacto && <h1>{editando ? 'Editar movimiento' : 'Registrar movimiento'}</h1>}
      <form onSubmit={enviar} noValidate className="formulario-rejilla">
        {/*
          Dos botones excluyentes en lugar de radios. `aria-pressed` es lo que comunica
          cuál está elegido a un lector de pantalla; el color solo lo refuerza.
          Al editar quedan deshabilitados: el tipo no es modificable (FR-020, FR-044).
        */}
        <div className="campo formulario-rejilla__ancho">
          <span className="campo__etiqueta" id="etiqueta-tipo">
            Tipo
          </span>
          <div className="selector-tipo" role="group" aria-labelledby="etiqueta-tipo">
            {(['gasto', 'ingreso'] as const).map((t) => (
              <button
                key={t}
                type="button"
                aria-pressed={tipo === t}
                disabled={editando}
                onClick={() => setTipo(t)}
              >
                {t === 'gasto' ? 'Gasto' : 'Ingreso'}
              </button>
            ))}
          </div>
        </div>

        <CampoDeMonto
          valor={monto}
          alCambiar={(v) => {
            setMonto(v);
            if (motivos.monto) setMotivos((m) => ({ ...m, monto: undefined }));
          }}
          decimales={decimales}
          error={motivos.monto}
        />

        <SelectorCategoria
          categorias={categoriasOfrecidas()}
          valor={categoriaId}
          alCambiar={(id) => {
            setCategoriaId(id);
            if (motivos.categoria) setMotivos((m) => ({ ...m, categoria: undefined }));
          }}
          error={motivos.categoria}
        />

        {/*
          Moneda y fecha ya vienen con un valor válido, así que no llevan asterisco: no hay
          nada que la persona tenga que completar (FR-014, FR-016).
        */}
        <SelectorMoneda
          monedas={monedas.data ?? []}
          valor={monedaCodigo}
          alCambiar={setMonedaCodigo}
        />

        {/* FR-063: control nativo, que ya resuelve formato, tipeo y calendario. */}
        <CampoDeTexto
          etiqueta="Fecha"
          tipo="date"
          valor={fecha}
          alCambiar={setFecha}
          max={hoyLocal()}
        />

        <div className="formulario-rejilla__ancho">
          <CampoDeTexto
            etiqueta="Nota (opcional)"
            valor={nota}
            alCambiar={setNota}
            maxLength={LARGO_MAXIMO_NOTA + 1}
            error={
              notaLarga ? `La nota no puede superar los ${LARGO_MAXIMO_NOTA} caracteres.` : undefined
            }
          />
        </div>

        <div className="formulario-rejilla__ancho">
        {guardar.isError && (
          <p role="alert" className="aviso--error">
            {guardar.error.message}
          </p>
        )}

        {confirmacion && (
          <p role="status" className="aviso--exito">
            {confirmacion}
          </p>
        )}

        <button type="submit" className="boton--primario" disabled={guardar.isPending}>
          {guardar.isPending ? 'Guardando…' : editando ? 'Guardar cambios' : 'Registrar'}
        </button>
        </div>
      </form>
    </>
  );
}

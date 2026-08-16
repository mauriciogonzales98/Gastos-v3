import { useEffect, useState } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { pedir } from '../api/cliente';
import { useMonedas, useCategorias } from '../api/catalogos';
import { aDecimalDeApi } from '../comun/formatoDeMonto';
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

export default function MovimientoFormulario() {
  // FR-044: el tipo viene en "gasto" y determina las categorías que ofrece el selector.
  const [tipo, setTipo] = useState<Tipo>('gasto');
  const [monto, setMonto] = useState('');
  const [monedaCodigo, setMonedaCodigo] = useState('');
  const [categoriaId, setCategoriaId] = useState<number | ''>('');
  const [fecha, setFecha] = useState(hoyLocal);
  const [nota, setNota] = useState('');
  const [confirmacion, setConfirmacion] = useState('');

  const monedas = useMonedas();
  const categorias = useCategorias(tipo);
  const clienteDeConsultas = useQueryClient();

  // La moneda por defecto es la predeterminada del catálogo (FR-014, AC-38).
  useEffect(() => {
    if (!monedaCodigo && monedas.data?.length) {
      setMonedaCodigo((monedas.data.find((m) => m.esPredeterminada) ?? monedas.data[0]).codigo);
    }
  }, [monedas.data, monedaCodigo]);

  // Cambiar el tipo invalida la categoría elegida: ya no pertenece al tipo en curso.
  useEffect(() => setCategoriaId(''), [tipo]);

  const monedaElegida = monedas.data?.find((m) => m.codigo === monedaCodigo);
  const decimales = monedaElegida?.decimales ?? 2;

  const guardar = useMutation({
    mutationFn: (cuerpo: unknown) =>
      pedir('/api/movimientos', { method: 'POST', body: JSON.stringify(cuerpo) }),
    onSuccess: () => {
      clienteDeConsultas.invalidateQueries({ queryKey: ['movimientos'] });
      clienteDeConsultas.invalidateQueries({ queryKey: ['dashboard'] });
      // FR-052: confirmación visible y formulario listo para cargar otro. Se vacían monto y
      // nota; tipo, fecha, moneda y categoría conservan lo último usado, que es lo que hace
      // barata la carga sucesiva (SC-004).
      setConfirmacion('Movimiento guardado.');
      setMotivos({});
      setMonto('');
      setNota('');
    },
  });

  // Motivos de rechazo por campo. Se calculan al enviar y no mientras se tipea, para no
  // marcar en rojo un campo que la persona todavía está completando.
  const [motivos, setMotivos] = useState<{ monto?: string; categoria?: string }>({});

  const notaLarga = nota.trim().length > LARGO_MAXIMO_NOTA;
  const cargando = monedas.isPending || categorias.isPending;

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

    guardar.mutate({
      tipo,
      monto: montoDeApi!,
      monedaCodigo,
      categoriaId,
      fecha,
      nota: nota.trim() || null,
    });
  }

  if (cargando) return <p aria-live="polite">Cargando catálogos…</p>;

  return (
    <>
      <h1>Registrar movimiento</h1>
      <form onSubmit={enviar} noValidate>
        <fieldset>
          <legend>Tipo</legend>
          {(['gasto', 'ingreso'] as const).map((t) => (
            <label key={t} style={{ marginRight: 'var(--espacio)' }}>
              <input
                type="radio"
                name="tipo"
                value={t}
                checked={tipo === t}
                onChange={() => setTipo(t)}
              />{' '}
              {t === 'gasto' ? 'Gasto' : 'Ingreso'}
            </label>
          ))}
        </fieldset>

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
          categorias={categorias.data ?? []}
          valor={categoriaId}
          alCambiar={(id) => {
            setCategoriaId(id);
            if (motivos.categoria) setMotivos((m) => ({ ...m, categoria: undefined }));
          }}
          error={motivos.categoria}
        />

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

        <CampoDeTexto
          etiqueta="Nota (opcional)"
          valor={nota}
          alCambiar={setNota}
          maxLength={LARGO_MAXIMO_NOTA + 1}
          error={notaLarga ? `La nota no puede superar los ${LARGO_MAXIMO_NOTA} caracteres.` : undefined}
        />

        {guardar.isError && (
          <p role="alert" style={{ color: 'var(--peligro)' }}>
            {guardar.error.message}
          </p>
        )}

        {confirmacion && (
          <p role="status" style={{ color: 'var(--exito)' }}>
            {confirmacion}
          </p>
        )}

        <button type="submit" disabled={guardar.isPending}>
          {guardar.isPending ? 'Guardando…' : 'Guardar'}
        </button>
      </form>
    </>
  );
}

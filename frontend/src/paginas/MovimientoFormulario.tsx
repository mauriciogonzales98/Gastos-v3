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
      setMonto('');
      setNota('');
    },
  });

  const notaLarga = nota.trim().length > LARGO_MAXIMO_NOTA;
  const cargando = monedas.isPending || categorias.isPending;

  function enviar(evento: React.FormEvent) {
    evento.preventDefault();
    setConfirmacion('');

    const montoDeApi = aDecimalDeApi(monto);
    if (!montoDeApi || categoriaId === '' || notaLarga) return;

    guardar.mutate({
      tipo,
      monto: montoDeApi,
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

        <CampoDeMonto valor={monto} alCambiar={setMonto} decimales={decimales} />

        <SelectorCategoria
          categorias={categorias.data ?? []}
          valor={categoriaId}
          alCambiar={setCategoriaId}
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

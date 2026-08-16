/**
 * Cliente HTTP de la API.
 *
 * - `credentials: 'include'` para que viaje la cookie de sesión (FR-003).
 * - `X-Client-Timezone` en cada request: el servidor resuelve "hoy" y los límites del mes
 *   en la zona del usuario, no en la suya (FR-039, D-05).
 * - Un 401 significa sesión ausente o vencida: lo señalizamos con un error tipado para que
 *   la capa de rutas redirija a login sin ejecutar la acción (AC-05, AC-36, FR-053).
 */

export class ErrorDeSesion extends Error {
  constructor() {
    super('La sesión no está activa o venció.');
    this.name = 'ErrorDeSesion';
  }
}

/**
 * No se pudo hablar con el servidor: está caído, no hay red, o la respuesta no llegó.
 * Es distinto de que el servidor haya rechazado los datos, y el mensaje tiene que decirlo
 * (FR-054): con un mensaje genérico, la persona corrige lo que escribió una y otra vez
 * mientras el problema está en otro lado.
 */
export class ErrorDeComunicacion extends Error {
  constructor(readonly causa: unknown) {
    super('No se pudo contactar al servidor. Revisá tu conexión y probá de nuevo.');
    this.name = 'ErrorDeComunicacion';
  }
}

/** Rechazo con motivo mostrable al usuario (FR-022). */
export class ErrorDeApi extends Error {
  constructor(
    readonly status: number,
    readonly detalle: string,
  ) {
    super(detalle);
    this.name = 'ErrorDeApi';
  }
}

const zonaDelCliente = () => Intl.DateTimeFormat().resolvedOptions().timeZone;

export async function pedir<T>(ruta: string, opciones: RequestInit = {}): Promise<T> {
  let respuesta: Response;
  try {
    respuesta = await fetch(ruta, {
      ...opciones,
      credentials: 'include',
      headers: {
        'Content-Type': 'application/json',
        'X-Client-Timezone': zonaDelCliente(),
        ...opciones.headers,
      },
    });
  } catch (causa) {
    // `fetch` solo rechaza cuando la petición no llegó a completarse: servidor caído, red
    // cortada, CORS. Un 4xx o 5xx resuelve normalmente y se trata más abajo.
    throw new ErrorDeComunicacion(causa);
  }

  // 502, 503 y 504 son el servidor diciendo que no está en condiciones de atender, no un
  // rechazo de lo que se le mandó.
  if (respuesta.status === 502 || respuesta.status === 503 || respuesta.status === 504) {
    throw new ErrorDeComunicacion(respuesta.status);
  }

  // Un 401 de las rutas anónimas de autenticación NO significa "sesión vencida": significa
  // credenciales incorrectas (FR-043). Mapearlo a ErrorDeSesion mostraría el mensaje
  // equivocado en cada login fallido y dispararía una redirección innecesaria.
  const esEntradaDeAutenticacion =
    ruta === '/api/auth/login' || ruta === '/api/auth/registro';

  if (respuesta.status === 401 && !esEntradaDeAutenticacion) {
    throw new ErrorDeSesion();
  }

  if (!respuesta.ok) {
    let detalle = 'No se pudo completar la operación.';
    try {
      const cuerpo = await respuesta.json();
      detalle = cuerpo?.detail ?? detalle;
    } catch {
      // El cuerpo no era problem+json: nos quedamos con el mensaje genérico.
    }
    throw new ErrorDeApi(respuesta.status, detalle);
  }

  return respuesta.status === 204 ? (undefined as T) : ((await respuesta.json()) as T);
}

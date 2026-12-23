import type { ProblemDetails } from './problem'
import { isProblem } from './problem'

/** Resultado de una llamada: los datos o el problema que devolvió la API. Nunca lanza excepciones. */
export type ApiResult<T> = { data: T; problem?: undefined } | { data?: undefined; problem: ProblemDetails }

const readOnly = new Set(['GET', 'HEAD', 'OPTIONS'])

let antiforgeryToken = ''
let sessionLost = () => {}

/** Lo entrega GET /api/session. Vive solo en memoria. */
export function setAntiforgeryToken(token: string) {
  antiforgeryToken = token
}

/** Qué hacer cuando la API responde 401: la sesión venció o se cerró desde otro lugar. */
export function onSessionLost(handler: () => void) {
  sessionLost = handler
}

/**
 * El fetch de toda la app (también el del cliente tipado). La sesión va en una cookie HttpOnly que el navegador envía solo;
 * aquí se agrega el token antiforgery que la API exige en cada escritura (standards/05).
 */
export async function apiFetch(input: RequestInfo | URL, init?: RequestInit): Promise<Response> {
  const request = new Request(input, init)
  if (!readOnly.has(request.method)) request.headers.set('X-XSRF-TOKEN', antiforgeryToken)

  const response = await fetch(request)
  // En /api/session un 401 es "contraseña incorrecta", no una sesión perdida.
  if (response.status === 401 && !new URL(request.url).pathname.startsWith('/api/session')) sessionLost()
  return response
}

export async function send<T = void>(method: string, path: string, body?: unknown): Promise<ApiResult<T>> {
  try {
    const response = await apiFetch(new URL(path, window.location.origin), {
      method,
      headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
      body: body === undefined ? undefined : JSON.stringify(body),
    })
    if (response.status === 429) {
      return { problem: { status: 429, title: `Demasiados intentos. Espera ${response.headers.get('Retry-After') ?? 60} segundos.` } }
    }
    const text = await response.text()
    const content: unknown = text ? JSON.parse(text) : undefined
    if (response.ok) return { data: content as T }
    return { problem: isProblem(content) ? content : { status: response.status, title: 'Ocurrió un error inesperado.' } }
  } catch {
    return { problem: { title: 'No se pudo conectar con el servidor. Intenta de nuevo.' } }
  }
}

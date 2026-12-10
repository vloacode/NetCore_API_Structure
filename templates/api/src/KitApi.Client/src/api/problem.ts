/** Respuesta de error de la API (RFC 9457 + extensiones del kit, standards/08). */
export interface ProblemDetails {
  type?: string
  title?: string
  status?: number
  detail?: string
  code?: string
  traceId?: string
  errors?: Record<string, string[]>
}

export function isProblem(value: unknown): value is ProblemDetails {
  return typeof value === 'object' && value !== null && ('title' in value || 'status' in value)
}

/** Errores por campo con claves en camelCase, listos para mostrar junto a cada input. */
export function fieldErrors(problem: ProblemDetails | undefined): Record<string, string> {
  const result: Record<string, string> = {}
  for (const [key, messages] of Object.entries(problem?.errors ?? {})) {
    const name = key.charAt(0).toLowerCase() + key.slice(1)
    if (messages[0]) result[name] = messages[0]
  }
  return result
}

/** Mensaje general para el usuario (nunca el detalle técnico). */
export function problemMessage(problem: ProblemDetails | undefined): string {
  if (!problem) return 'No se pudo conectar con el servidor. Intenta de nuevo.'
  return problem.title ?? 'Ocurrió un error inesperado.'
}

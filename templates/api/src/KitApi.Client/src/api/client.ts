import createClient from 'openapi-fetch'
import type { paths } from './schema'

/**
 * Cliente de la API tipado desde OpenAPI (src/api/schema.d.ts).
 * Mismo origen: las cookies viajan solas y no hace falta CORS.
 */
export const api = createClient<paths>({ baseUrl: '' })

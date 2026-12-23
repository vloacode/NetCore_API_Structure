import createClient from 'openapi-fetch'
import type { paths } from './schema'
//#if (security)
import { apiFetch } from './http'
//#endif

/**
 * Cliente de la API tipado desde OpenAPI (src/api/schema.d.ts).
 * Mismo origen: las cookies viajan solas y no hace falta CORS.
 */
//#if (security)
export const api = createClient<paths>({ baseUrl: '', fetch: apiFetch })
//#else
export const api = createClient<paths>({ baseUrl: '' })
//#endif

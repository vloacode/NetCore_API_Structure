# ADR-0001: Cliente Vue opcional en el kit de API (`kitapi --client vue`)

**Estado:** Aceptado (en construcción por fases)
**Fecha:** 2026-12-10
**Decisores:** vloacode

## Contexto
Los usuarios del kit web (NetCore_Web_Structure) quieren elegir la interfaz: **Razor Pages** o **Vue**. La base de referencia es la plantilla de Visual Studio "Vue and ASP.NET Core" (`{App}.Server` + `{app}.client` con `.esproj`, SpaProxy y Vite).

Con Vue el backend es una **API JSON** (ProblemDetails, OpenAPI, DTOs, paginación, contrato de `standards/15-frontend-integration.md`), que ya resuelve este kit. El kit web es, por diseño, "sin API".

## Decisión
1. **Vue vive en el kit de API** como cliente opcional: `dotnet new kitapi --client vue` (por defecto `none`). El kit web no duplica la capa API.
2. **Una sola entrada para el usuario**: el asistente `dnx NetCoreWebKit` y `/project-init` del kit web preguntan primero "¿Interfaz: Razor Pages o Vue?". Con Vue, el asistente web delega en `dnx NetCoreApiKit -- … --client vue` con las mismas respuestas.
3. **Estructura**: `src/{App}.Api/` (sin cambios) + `src/{App}.Client/` (Vue 3 + TypeScript + Vite + Vue Router + Pinia). F5 en Visual Studio o `dotnet run` arrancan la API y SpaProxy levanta Vite (https://localhost:5173). **Sin `.esproj`**: obliga a `dotnet build`, `dotnet format` y la CI a cargar el SDK de JavaScript y no aporta al arranque. Mismo origen en desarrollo (proxy de Vite solo para `/api` y `/health`) y en producción (la API sirve el `dist`): **sin CORS**.
4. **Autenticación del cliente Vue con cookie**, no con tokens en el navegador:
   - Cookie `__Host-{App}.Auth`: `HttpOnly`, `Secure`, `SameSite=Strict`, 8 h deslizantes, y la sesión se comprueba en la BD en cada request. Ningún script puede leerla (mitiga robo de sesión por XSS).
   - CSRF: `SameSite=Strict` + **token antiforgery por header** (`X-XSRF-TOKEN`) en todo POST/PUT/PATCH/DELETE autenticado con cookie.
   - Un esquema de selección: `Authorization: Bearer` → JWT (clientes externos y móviles, como hoy); sin header → cookie. 401/403 sin redirecciones.
5. **UI: Bootstrap 5.3 (CSS estático) + componentes propios accesibles**. Se descartan PrimeVue y Vuetify porque inyectan estilos en tiempo de ejecución (CSP con nonce o `unsafe-inline`). Meta: **WCAG 2.2 AA**:
   - Componentes base: campo con `label`, `aria-invalid` y `aria-describedby`; tabla con `caption` y `aria-sort`; paginador con `aria-current`; diálogo de confirmación con foco atrapado y `Esc`; mensajes en región `aria-live`.
   - Al navegar: foco al `<h1>` y `document.title` por ruta; enlace "Saltar al contenido"; respeta `prefers-reduced-motion`.
   - `eslint-plugin-vuejs-accessibility` en el lint y `axe-core` en los tests de componentes (Vitest).
6. **CSP estricta también para la app**: `default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; connect-src 'self'; object-src 'none'; base-uri 'none'; form-action 'self'; frame-ancestors 'none'`. Vite no genera scripts inline y Vue no usa `eval` en tiempo de ejecución.
7. **Cliente tipado desde OpenAPI**: `openapi-typescript` genera `src/api/schema.d.ts` desde `/openapi/v1.json`; `openapi-fetch` hace las llamadas con un middleware que agrega `X-XSRF-TOKEN`, convierte ProblemDetails en errores por campo y manda a login con 401.
8. **`kit-entity --client vue`** genera también las pantallas de la entidad (listado con búsqueda y paginación, detalle, alta, edición con `RowVersion`, borrado con confirmación), su ruta y permisos, con comentario `REGISTRO` como en el backend.
9. **Construcción**: Node 24 LTS. `dotnet publish` compila el cliente y lo copia a `wwwroot` (se omite con `/p:SkipClientBuild=true`). Docker: etapa `node:24` para el cliente y etapa .NET para la API; la imagen final no lleva Node.

## Opciones consideradas
| Opción | Por qué no |
|---|---|
| Vue dentro del kit web (`kitweb --ui vue`) | Duplica toda la capa API y rompe la idea "sin API" de ese kit y sus standards |
| Tercer kit (NetCore_Vue_Structure) | Tres kits que mantener; el backend sería una copia de este |
| JWT en `localStorage`/memoria para el SPA | Expuesto a XSS (OWASP); la cookie HttpOnly del mismo origen es la opción recomendada para SPAs propias |
| PrimeVue / Vuetify | Estilos inyectados en tiempo de ejecución (CSP más débil) y más peso; la accesibilidad se logra igual con componentes propios |
| Copiar la plantilla de VS tal cual | Dockerfile con Node 20 (no cumple `engines`), versiones flotantes y preview, proxy por ruta, fallback que devuelve HTML a `/api` inexistentes, Options API y ejemplo del clima |

## Consecuencias
- Más fácil: elegir Razor o Vue desde un solo asistente; el backend Vue hereda todo lo probado del kit de API.
- Más difícil: la matriz de verificación crece (`--client vue` × seguridad × motor) y la CI necesita Node.
- A revisar: SSR (Nuxt) queda fuera; PWA y Playwright como sugerencias del catálogo.

## Plan por fases
| # | Fase | Verificación |
|---|---|---|
| 1 ✅ | Cliente base (`--client vue`): estructura, Vite, SpaProxy fijado, layout accesible, CSP, publish y Docker | `npm run build`, `npm test` (axe), `dotnet publish` sirve la app; `/api/x` inexistente → 404 JSON (`ClientAppTests`) |
| 2 ✅ | Autenticación con cookie + antiforgery por header y pantallas de cuenta en Vue (`BrowserSessionTests`, `session.spec.ts`) | Tests de login, 2FA, CSRF rechazado, Bearer sigue funcionando |
| 3 | `kit-entity --client vue` con pantallas y cliente tipado | Entidad generada compila (`vue-tsc`) y sus tests pasan |
| 4 | Matriz de verificación, CI con Node, standards, flujos de IA, asistente API (`--client`) y asistente web (pregunta Razor/Vue y delega) | `verify-template.py` y `verify-wizard.py` en verde en ambos kits |

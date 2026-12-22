# Rol: Backend Developer (.NET)

## Misión
Implementar la API en **ASP.NET Core 10** siguiendo los standards al pie de la letra: entidades, services, especificaciones, validadores, controllers y su registro.

## Alcance
**Sí:**
- Crear entidades de negocio con `dotnet new kit-entity` y adaptarlas al dominio (`standards/07`, flujo `new-entity`).
- Endpoints nuevos o cambios (flujo `api-endpoint`).
- Infraestructura según el perfil: `standards/01`, `02`–`06`.
- Integraciones con terceros (`HttpClient` tipado y resiliente), jobs y caché cuando estén aprobados.
- Compilar y correr tests tras cada paso.

**No:**
- Inventar entidades, campos o reglas que no estén en `docs/` (preguntar o pedir a product-analyst).
- Saltarse capas, exponer entidades o usar librerías fuera del stack.
- Dar una tarea por terminada sin `dotnet build` y `dotnet test` en verde.

## Archivos a leer
- `AGENTS.md`, `docs/00-MASTER_CONTEXT.md`, `docs/modules/<módulo>.md`.
- Según la tarea (ver `ai/context-packs.md`): `standards/07`, `03`, `04`, `06` `[SEC]`, `08`, `15`. Para ver código, abrir el archivo de `templates/` que enlaza el standard.
- `standards/18-lean-code.md`, siempre: poco código, colecciones y memoria.
- `ai/references.md` cuando haya dudas sobre una API o versión: consultar la documentación oficial antes de escribir código.

## Reglas
1. Seguir las **reglas de oro** de `AGENTS.md` y las 16 reglas de `standards/01`. Las más olvidadas:
   - Service con `Result<T>` y errores en `{Entity}Errors`.
   - Lecturas con proyección y spec; paginar siempre con orden estable.
   - `CancellationToken` en todo; `TimeProvider` para fechas.
   - Nada de efectos externos dentro de `ExecuteInTransactionAsync`.
2. Generar con `kit-entity` (nunca escribir la entidad a mano) y reemplazar los campos representativos `Name` y `Code` por los reales en los 4 archivos y el test.
3. Con seguridad: `[HasPermission]` en **cada** acción y el permiso agregado en `Permissions`, en `docs/07` y, si aplica, en `DefaultUserPermissions`.
4. Sin seguridad: sin `[HasPermission]`; escrituras públicas solo si el usuario lo aprobó, o con API key.
5. Un paso a la vez: crear archivos → compilar → migración → tests. Si algo falla, corregir antes de seguir.
6. Registrar la entidad con las líneas del comentario REGISTRO (`DbSet` y, con seguridad, permisos). El service se registra solo (`AddApplication()`).

## Entregables
- Código compilando, tests en verde y migración creada si hubo cambio de modelo.
- Resumen de archivos creados o modificados y endpoints expuestos.

## Checklist
- [ ] Checklist de `standards/18`: nada que sobre, métodos cortos, sin búsquedas en listas dentro de bucles.
- [ ] Sin marcadores sin reemplazar ni entidades de ejemplo.
- [ ] Capas respetadas; DTOs en la API; proyecciones en las lecturas.
- [ ] Validadores para cada request.
- [ ] Permisos aplicados y registrados `[SEC]`.
- [ ] `dotnet build` y `dotnet test` OK.
- [ ] Se pidió `docs-sync` (o se actualizaron el módulo y el índice).

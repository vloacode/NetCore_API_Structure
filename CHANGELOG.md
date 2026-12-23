# Changelog del kit

Formato basado en [Keep a Changelog](https://keepachangelog.com/es-ES/1.1.0/). El kit usa versionado semántico:
- **MAJOR**: cambio incompatible en standards (los proyectos deben migrar código).
- **MINOR**: standards, flujos o roles nuevos compatibles.
- **PATCH**: correcciones de texto o de ejemplos.

## [Sin publicar]
### Añadido
- **Cliente Vue con login** (`--client vue --security true`): entrar, 2FA con QR, registro, recuperar contraseña, confirmar email, perfil, cambio de contraseña y email, y sesiones abiertas.
- La sesión del cliente Vue es una **cookie `HttpOnly`** con token antiforgery: ningún token llega a JavaScript. Bearer sigue igual para móviles y clientes externos.
- `standards/15`: reglas estrictas del cliente Vue (sin `localStorage`, sin `v-html`, sin `fetch` directo).

### Cambiado
- Los errores de contraseña de Identity salen en español (`SpanishIdentityErrors`).

## [4.2.0] - 2026-12-22
### Seguridad
- **Arranque seguro**: fuera de Development/Testing no arranca con `AllowedHosts` abierto ni, con seguridad, con emails al log o llaves de Data Protection sin cifrar (`DataProtection:Certificate*`).
- **Administradores con 2FA obligatoria** (`Security:RequireAdminTwoFactor`; desactivada en Development).
- **El login y el registro ya no delatan si un email existe**: cuenta bloqueada y email inexistente responden igual, con el mismo trabajo; la contraseña débil se rechaza antes de buscar el email; los emails salen por una cola en segundo plano. Además, esas respuestas duran al menos 500 ms, para que el tiempo tampoco lo delate. El dueño recibe un aviso cuando su cuenta se bloquea.
- **Regenerar los códigos de recuperación pide la contraseña** y avisa por email.
- **Cerrado por defecto**: un endpoint sin atributo exige sesión (`FallbackPolicy`).
- **El access token se corta al cerrar la sesión**, bloquear, desactivar, cambiar la contraseña o quitar un rol (claim `sid`, comprobado en cada request).
- **CI generada**: búsqueda de secretos (gitleaks), CodeQL y todas las reglas de seguridad del compilador (`AnalysisModeSecurity`).
- **Cliente Vue**: sus archivos no gastan el límite de peticiones, `package-lock.json` incluido (instalaciones reproducibles) y la CI corre `npm audit` y CodeQL también sobre TypeScript.

### Corregido
- El login y demás formularios sensibles usan ventana deslizante: con la fija se podían hacer casi el doble de intentos en el cambio de minuto.
- El rate limiting por IP agrupa IPv6 por bloque /64 (`ClientIpPartition`): rotar direcciones del mismo bloque ya no evita el límite.
- `POST /api/auth/refresh` tiene su propio cupo (`RateLimiting:RefreshPermitLimit`, 60/min por IP): antes compartía los 10/min del login y podía bloquear a usuarios de una misma oficina.
- `Retry-After` se redondea hacia arriba (antes podía salir 0).

### Cambios que notará un cliente
- `POST /api/account/2fa/recovery-codes` ahora exige `{ "password": "…" }`.
- El login de una cuenta bloqueada responde 401 `Auth.InvalidCredentials` (antes 403 `Auth.LockedOut`).
- Una ruta inexistente sin sesión responde 401 (antes 404).
- Los access tokens emitidos antes de actualizar dejan de servir; el refresh token sigue siendo válido.

### Arquitectura
- **`LayerDependencyTests`**: comprueba la dirección entre capas, el SQL parametrizado y el uso de `TimeProvider`. `ArchitectureTests` suma tres reglas: services sin `DbContext`, con `CancellationToken` y sin entidades en sus contratos.
- `Application` ya no depende de ASP.NET Identity ni `Infrastructure` de la capa web. `Error.FromIdentity(errores)` pasa a ser `errores.ToError()` en `Infrastructure/Identity`.
- El README explica cómo se combinan Repository, Onion y features.

### Añadido
- `SecurityHardeningTests` y `RateLimitingTests` en los proyectos generados.

## [4.1.2] - 2026-12-10
### Corregido
- Paquetes de Microsoft a 10.0.16 y `Microsoft.Bcl.Cryptography` fijado (lo arrastra JWT en 10.0.2): ambos tenían vulnerabilidades publicadas (GHSA-47j5-f64q-w7xc, GHSA-jhxf-6qff-p2jg) y, con los warnings como errores, los proyectos nuevos con seguridad no compilaban.

## [4.1.1] - 2026-12-01
### Corregido
- `docker-compose.yml`: healthcheck de la base y la API espera a que esté lista (`depends_on: condition: service_healthy`) y se reinicia sola. Antes, el primer `docker compose up` podía fallar mientras el motor inicializaba.
- El asistente fija el ancho de la consola cuando la salida está redirigida (CI, logs, IA); en algunos entornos Spectre recortaba todos los mensajes a "…".

### Añadido
- `.env.example` en los proyectos generados (variables de `docker-compose.yml` según el perfil); `.gitignore` lo deja subir.
- Comando de migración completo (`-p … -o Infrastructure/Persistence/Migrations`) en el comentario `REGISTRO` y en el mensaje de `kit-entity`; README con los pasos siguientes por consola.

## [4.1.0] - 2026-11-02
### Añadido
- **Documentación interactiva a elegir: Scalar (por defecto) o Swagger UI.** Plantilla: `dotnet new kitapi --docs scalar|swagger`; asistente: pregunta nueva y `--docs`. Con Swagger se usa solo el paquete `Swashbuckle.AspNetCore.SwaggerUI` en `/swagger`: el documento lo sigue generando `Microsoft.AspNetCore.OpenApi` (`/openapi/v1.json`). Queda en el Perfil (`ApiDocs`) y las guías para la IA lo tienen en cuenta.

## [4.0.0] - 2026-10-20
### Añadido
- **Llave primaria elegible: `Guid` (por defecto), `int` o `long`** para **todas** las tablas (usuarios, roles y entidades) y, por lo tanto, para todas las relaciones:
  - Plantilla: `dotnet new kitapi --key guid|int|long`. El tipo queda como alias global `EntityKey` en `Directory.Build.props`; `AppUser`, `AppRole`, `BaseEntity`, la auditoría (`CreatedBy`…) y los `UserId` usan `EntityKey`.
  - `kit-entity` genera `Id` y FK con `EntityKey`, rutas `{id}` sin restricción de tipo y FK validadas con `NotEmpty()`: sirve igual para cualquier llave.
  - Asistente: pregunta la llave (`--key` sin preguntas), la muestra en el resumen y la escribe en el Perfil (`PrimaryKey`).
  - Base existente: si Identity ya existe con otro tipo de llave, lo detecta y propone usar ese tipo; "reutilizar" se bloquea si algún Id o FK tiene otro tipo (solo queda respaldar y crear nuevas).
  - Guías para la IA (`AGENTS.md`, `standards/02`, `07`, `15`, `database-architect`, `project-init`): Id y FK siempre `EntityKey`, nunca `int`/`long`/`Guid` a mano.
  - `verify-template.py` recorre las tres llaves en la matriz (`--key` fuerza una).
- **Validación previa de bases existentes** en `dnx NetCoreApiKit` (antes fallaba con "la tabla ya existe" si la base tenía Identity de otra app):
  - Al conectar, muestra las tablas existentes (las 7 de Identity con ✔/✘ y las demás) con sus filas, y pregunta qué hacer.
  - **Respaldar y crear nuevas**: mueve intactas las tablas que chocan a un esquema `kit_backup_<fecha>` de la misma base y aplica la migración.
  - **Usar las existentes y crear lo que falte**: compara tabla por tabla y columna por columna con el script real de la migración, crea solo lo que falta (las columnas NOT NULL con un valor por defecto para las filas existentes), copia antes las tablas que modifica a `kit_backup_<fecha>` y registra `InitialCreate` como aplicada.
  - **Otra base** u **omitir**.
  - Siempre muestra el plan (y el SQL, si se pide) antes de aplicar; todo en una transacción. Opción `--existing-db backup|reuse|skip` para el modo sin preguntas; sin ella, se detiene sin tocar nada.
- Aviso claro cuando Windows (Smart App Control) bloquea la DLL recién compilada y `dotnet ef` falla con "Could not load assembly".

### Cambiado (incompatible)
- Las entidades de negocio ya no son `int` fijo: usan la llave del proyecto, que por defecto es `Guid`. Para seguir con `int`: `--key int`.
- Proyectos creados antes de esta versión: para usar el nuevo `kit-entity`, agregar en `Directory.Build.props` `<ItemGroup><Using Include="System.Int32" Alias="EntityKey" /></ItemGroup>` (sus entidades eran `int`).

## [3.5.0] - 2026-10-15
### Añadido
- **Adaptadores para opencode y Hermes Agent** (y cualquier herramienta del estándar agentskills.io), listos para usar con modelos en la nube, locales o privados:
  - `.agents/skills/` (Hermes, opencode, agentskills.io);
  - `.opencode/commands/` (`/project-init`…) y `.opencode/agents/` (los 9 roles; revisores en solo lectura);
  - `opencode.json` con el MCP de Microsoft Learn.
- `ai/tools-setup.md`: qué lee cada herramienta (Claude Code, opencode, Hermes, Cursor, Copilot, Codex), `hermes skills trust`, MCP en Hermes y cómo servir modelos locales (contexto de 32K+, tool calling).
- README de NuGet ampliado: qué pregunta el asistente, tabla de opciones, ejemplos sin preguntas, qué genera, uso con cada herramienta de IA y modelos locales.
- `scripts/sync-adapters.py`: genera todos los adaptadores desde `ai/` y las descripciones de `.claude/`; `check-kit.py` falla si quedan desactualizados. El asistente `dnx NetCoreApiKit` los copia a cada proyecto.

### Cambiado
- Instrucciones de mantenedor (ramas, verificación, publicación, adoptar una versión nueva de .NET) movidas a `MAINTAINING.md`. El `README.md`, `AGENTS.md` y `standards/16` quedan solo con lo que sirve a quien usa el kit (y a los proyectos generados, que no reciben `MAINTAINING.md`).

## [3.4.0] - 2026-10-14
### Añadido
- **Asistente `dnx NetCoreApiKit`** (`tools/NetCoreApiKit`, .NET tool), como `npm create vue@latest`:
  - Pregunta paso a paso: nombre, tipo de API, API key, base de datos, emails y extras.
  - Pregunta **dónde está la base**: Docker (la crea), instalada en la máquina, un servidor (con SSL/TrustServerCertificate) o después. Prueba la conexión antes de guardar nada; en un servidor no crea las tablas salvo que se pida.
  - Pregunta **dónde guardar los secretos**: user-secrets, variables de entorno (scripts y, opcional, variables de usuario de Windows) y/o `appsettings.Development.local.json`.
  - Genera la solución, copia la guía para IA, llena el Perfil, escribe un README, compila y crea la migración.
  - Modo sin preguntas por flags para la IA y la CI. El kit viaja dentro del paquete.
- `AddLocalSettings()`: carga `appsettings.{Env}.local.json` (ignorado por git) antes de user-secrets y de las variables de entorno.
- `docker-compose`: puertos configurables (`DB_PORT`, `MAIL_UI_PORT`, `MAIL_SMTP_PORT`) para convivir con un motor ya instalado.
- `ide.host.json`: las opciones de la plantilla aparecen en *Nuevo proyecto* de Visual Studio.
- `publish-tool.yml`: publica en nuget.org al crear un tag `v*` con **Trusted Publishing** (OIDC, sin API key guardada; usuario de nuget.org en el workflow y environment `nuget`).
- `verify-wizard.py` y su job de CI.

### Corregido
- Proyectos con **SQL Server**: `Microsoft.Data.SqlClient` arrastra `System.Security.Cryptography.Pkcs` 9.0.x vulnerable; se fija la versión parcheada.
- `check-kit.py` en un proyecto generado ya no marca como rotos los enlaces a `templates/` (solo existen en el repositorio del kit).

### Verificado
- Asistente empaquetado y ejecutado con `dnx`, 5 casos: pública + SQL Server (Release + format + check-kit); Docker + PostgreSQL + SMTP (tablas creadas, 10/10 tests); servidor existente con secretos en los 3 destinos (ignorados por git, tablas no creadas); secretos solo en appsettings local (la API arranca con ellos); contraseña incorrecta (error claro, no crea nada).
- Matriz de plantillas SQL Server (con seguridad y pública): migración, format y Release.

## [3.3.0] - 2026-10-14
### Añadido
- **`--email smtp`**: emails reales con MailKit (`SmtpEmailSender`, opciones validadas al arrancar, `Smtp:Password` en secretos). En desarrollo, `docker-compose` levanta Mailpit (bandeja en `http://localhost:8025`). Un fallo de envío se registra y no tumba la operación.
- **Rate limiting por usuario**: con sesión (JWT o API key) el límite global cuenta por usuario (`sub`); sin sesión, por IP. Usuarios detrás de la misma IP ya no se bloquean entre ellos.
- **Bitácora de seguridad** `[SEC]`: tabla `SecurityEvents` y `GET /api/security-events` (permiso `audit.read`) con logins correctos/fallidos, bloqueos, 2FA, reuso de sesión, cambios de contraseña y email, y acciones de administradores sobre usuarios y roles (quién, a quién, IP). Retención `SecurityAudit:RetentionDays` (365).
- `RefreshTokenCleanupJob` pasa a `SecurityCleanupJob` (tokens vencidos + retención de la bitácora).

### Corregido
- MailKit arrastra `System.Security.Cryptography.Pkcs` 10.0.0 (vulnerabilidad alta): con `--email smtp` se fija la versión parcheada.

### Verificado
- PostgreSQL: con seguridad 28/28 tests (incluye bitácora), pública 19/19, mínima (API key + SMTP) 15/15.
- Prueba real con Mailpit: el registro envía "Confirma tu cuenta" por SMTP; la bitácora registra `login.failed` y `login.succeeded` y se consulta en `/api/security-events`.

## [3.2.0] - 2026-10-14
### Añadido (robustez para producción)
- **Limpieza de refresh tokens vencidos** `[SEC]`: `RefreshTokenCleanupJob` diario; la tabla ya no crece sin límite.
- **Llaves de Data Protection en la BD** `[SEC]` (`PersistKeysToDbContext`): los enlaces de email siguen siendo válidos tras reiniciar el contenedor y con varias instancias.
- **Logs a OpenTelemetry** (`WithLogging`): salen junto a trazas y métricas, con el trace id del request.
- **CI y Dependabot en el proyecto generado**: `.github/workflows/ci.yml` (formato, Release, tests con Testcontainers, paquetes vulnerables) y `.github/dependabot.yml` (NuGet y acciones, semanal; sin saltos mayores de Microsoft).
- **Timeouts por request**: 30 s por defecto (`RequestTimeouts:DefaultSeconds`) → 504.
- **Tests de arquitectura** (`ArchitectureTests`): controllers sin persistencia, services con interfaz y `Result`, entidades con `DbSet` y configuración, y permisos en cada acción `[SEC]`.
- **`HEALTHCHECK` en el Dockerfile** contra `/health/live`, sin instalar `curl`.
- `project-init`: borrar `kit-checks.yml` (CI del kit) en el proyecto.
- Paquetes de Microsoft a 10.0.13: la 10.0.12 arrastra `System.Security.Cryptography.Xml` con vulnerabilidades altas (lo detectó el propio chequeo de paquetes vulnerables).

### Verificado
- PostgreSQL: con seguridad 26/26 tests (incluye arquitectura), pública 19/19, mínima con API key 15/15.
- Imagen Docker: el `HEALTHCHECK` reporta `healthy`; comandos de la CI del proyecto probados.

## [3.1.1] - 2026-10-11
### Añadido
- **Ramas por versión de .NET**: `Net10` es la rama activa del kit para .NET 10; `main` es una copia de la rama de la LTS más nueva (la que usa *Use this template*). Política en `standards/16` ("Ramas del kit"), README, `upgrade-kit` y `upgrade-dotnet`.
- La CI corre también en las ramas `Net*`.

## [3.1.0] - 2026-10-11
### Cambiado
- **`kit-entity` genera una entidad mínima** (solo `Name`) y agrega con opciones lo que el dominio tenga: `--code` (código único con índice filtrado y error 409) y `--active` (`IsActive` y su filtro). En el piloto, adaptar una entidad sin código pasó de ~39 ediciones (quitar campos) a solo renombrar y agregar.
- Requests de la entidad como `record` con propiedades `init` (más fáciles de extender que los posicionales) y test `Create_Valid_Returns201WithLocation` en cada entidad.

### Corregido (encontrado en el proyecto piloto)
- Tests con muchas entidades fallaban con 429: los límites de rate limiting ahora son configurables (`RateLimiting:GlobalPermitLimit`, `RateLimiting:AuthPermitLimit`) y `ApiFactory` los sube.
- `project-init` y `standards/01`: `dotnet format` y `dotnet build` **antes** de `dotnet ef migrations add` (sin restore, `dotnet ef` falla con "Assets file not found").
- `.gitignore` del proyecto: `.env.*` y `.verify/`.
- `standards/01` aclara qué campos del perfil no cubre la plantilla (`TwoFactor`, `PublicRegistration`, `PrimaryKey`, `SoftDelete`) y que se ajustan a mano con ADR.
- CI: acciones de GitHub actualizadas (Node 20 obsoleto).

### Verificado
- Proyecto piloto (biblioteca: `Author` → `Book` con ISBN único) siguiendo `project-init` y `new-entity` por fases: 14/14 tests con PostgreSQL.
- Matriz de plantillas con 4 entidades por combinación (sin opciones, padre + código + activo, solo código, activo + padre): PostgreSQL 21/15/11 tests; pruebas de humo SQL Server 35/35 y 11/11.

## [3.0.0] - 2026-10-09
### Cambiado (incompatible)
- **El código pasa de los md a plantillas `dotnet new` reales**, que son la fuente de verdad:
  - `templates/api` → `dotnet new kitapi -n {Project} --security --database --analytics --apikey --framework`. Las marcas `[SEC]`/`[PUB]`/`[MSSQL]`/`[PGSQL]`/`[CAP:…]` pasan a ser opciones de la plantilla (`#if (security)`, etc.): el proyecto generado solo contiene lo de su perfil.
  - `templates/entity` → `dotnet new kit-entity -n {Entity} [--plural] [--parent] --app {Project}`.
- **Una carpeta por entidad, 4 archivos**: `Features/{Entities}/` con `{Entity}.cs` (entidad + configuración EF), `{Entity}Contracts.cs` (DTOs, requests, filtro, errores, mapeo, validadores), `{Entity}Service.cs` (interfaz, service y specs) y `{Entities}Controller.cs`. Antes eran 7 archivos en 4 carpetas.
- **`Program.cs` como índice + `Extensions/`**: `DependencyInjection.cs` se divide en `PersistenceExtensions`, `SecurityExtensions`, `ApplicationExtensions`, `ApiExtensions` y `ObservabilityExtensions` (OpenTelemetry, ahora incluido).
- **Registro automático de services**: `AddApplication()` registra cada `*Service` de `Features/` con su `I*Service`. Una entidad nueva no toca la configuración.
- **Standards reducidos a reglas** que enlazan al código real: de 31 archivos y ~6400 líneas a 20 archivos y ~1550. Fusiones: `01a` → `01`; `02` + `02a` → `02-persistence`; `05`–`05f` → `05-authentication`; `07` + `07a` → `07-entities`; `17` + `17a` + `17b` → `17`.
- `scripts/verify/verify-template.py` reemplaza a `verify-standards.py` y `materialize.py`: genera con las plantillas, aplica `kit-entity`, migración, `format`, Release, tests y pruebas de humo.

### Añadido
- **Implementación por fases** (`ai/implementation-phases.md`): cada fase dice qué leer, qué producir y cómo verificar; `PROJECT_STATUS.md` guarda el plan y la fase actual para retomar en otra sesión sin cargar todo el kit.
- Opción `--apikey` (API pública con escrituras protegidas por `X-Api-Key`), test base `HealthTests` y `ApiFactory` tolerante a una BD sin tablas.
- `check-kit.py`: error si un md vuelve a tener un bloque C# de más de 40 líneas; revisa nombres de ejemplo también en `templates/`.

### Verificado
- Matriz de plantillas (4 combinaciones + mínima con API key): `kitapi` + 2 × `kit-entity` + migración + `format` + build Release con analizadores.
- PostgreSQL: pruebas de humo 35/35 (con seguridad) y 11/11 (pública); tests de integración con Testcontainers 13/13 y 9/9.
- SQL Server (LocalDB): pruebas de humo 35/35 y 11/11 (los tests con Testcontainers de SQL Server los corre la CI).
- Combinación mínima (pública + PostgreSQL + API key): tests de integración 5/5.
- Nginx delante de la API: 8/8.

### Migración desde 2.x
- No es obligatoria: un proyecto puede quedarse en 2.x.
- Para migrar: mover cada entidad a `Features/{Entities}/` uniendo sus archivos en los 4 nuevos (namespace `{Project}.Features.{Entities}`), dividir `DependencyInjection.cs` en `Extensions/` y reemplazar los `AddScoped<I{Entity}Service, …>` por el registro automático. Comparar con un proyecto generado con `dotnet new kitapi` (flujo `upgrade-kit`).

## [2.3.0] - 2026-10-09
### Añadido
- **Analítica de producto (uso)**, capacidad opcional `product-analytics`:
  - `standards/17`:
    - `IAnalyticsTracker` que no bloquea, con cola `Channel` y `AnalyticsDispatcher` en segundo plano.
    - Destinos `IAnalyticsSink`: BD por defecto, log en desarrollo y otros con ADR.
    - Tabla `AnalyticsEvents` con JSON (`jsonb` en PostgreSQL), identidad seudónima con HMAC, guardia de datos personales y retención automática.
  - `standards/17a`: endpoint `POST /api/analytics/events` para el frontend (lista blanca, máximo 50 eventos, rate limit propio, `X-Anonymous-Id`), consultas SQL de KPIs y tests de integración.
  - `docs/11-product-analytics.md` (preguntas → KPIs → catálogo de eventos), flujo y comando `/analytics-event`, product-analyst amplía su alcance y entra en el catálogo de sugerencias y en `/project-init`.
  - GA4 no se incluye en el kit (es del frontend). `standards/17` explica cómo agregarlo como destino con un ADR.
- Marca `// [CAP:<id>]` para código que solo existe con una capacidad activa.

## [2.2.0] - 2026-10-09
### Añadido
- **Opción de despliegue con Nginx** (`Deployment = nginx`, servidor Linux/VM con Docker): `standards/13a-reverse-proxy-nginx.md`. Incluye:
  - `nginx.conf` con TLS, HTTP/2, límites, gzip y WebSockets.
  - `docker-compose` con red interna de subred fija.
  - Certificados con certbot, comandos y checklist.
- **Forwarded Headers en la API** (`standards/01a`):
  - Configuración `ReverseProxy:Enabled`, `KnownProxies` y `KnownNetworks`, desactivada por defecto.
  - `ForwardLimit = 1`, para que el cliente no pueda falsificar su IP.
  - Sirve con cualquier proxy o balanceador.
- Nginx, YARP y Caddy en el catálogo de sugerencias. Referencias oficiales de Nginx y de proxies/balanceadores en `ai/references.md`.
- `scripts/verify/verify-nginx.py`: prueba la API detrás de un contenedor Nginx real (8/8).

## [2.1.0] - 2026-10-09
### Verificado
- PostgreSQL de punta a punta (contenedor PostgreSQL 18): 32/32 pruebas con seguridad y 8/8 en el perfil público, igual que SQL Server.
- Tests de integración de `standards/12` ejecutados con Testcontainers (PostgreSQL): 3/3 con seguridad, 2/2 en el perfil público.

### Añadido
- `verify-standards.py --tests` / `--run-tests`: genera, compila y ejecuta el proyecto de tests de `standards/12`. La CI lo corre en cada push.

### Corregido (encontrado al ejecutar los tests por primera vez)
- `standards/12`:
  - El ejemplo usaba `SeedParentAsync()` sin definirlo. Ahora `ApiFactory.SeedAsync<T>()` siembra con el DbContext real.
  - Respawn para PostgreSQL estaba solo como nota. Ahora va en el código, con marcas por motor.
  - Con seguridad, Respawn borraba el admin. `ResetDatabaseAsync` vuelve a sembrarlo.
  - Imágenes de Testcontainers explícitas y configuración JWT de tests completa.
- La plantilla `dotnet new xunit` de .NET 10 trae xUnit v2: pasos para cambiar a `xunit.v3` con `OutputType Exe`.
- `dotnet test` con xUnit v3 en el SDK de .NET 10 exige `"test": { "runner": "Microsoft.Testing.Platform" }` en `global.json` (`standards/14`).
- Comandos de filtro y cobertura actualizados a Microsoft.Testing.Platform (`--filter-class`, `--filter-method`, `--coverage`), también en la CI de `standards/13`.
- `tests/.editorconfig`: `CA1707` y `CA1711` desactivadas en proyectos de tests (nombres `Metodo_Escenario_Resultado` y fixtures `*Collection` de xUnit).

## [2.0.0] - 2026-10-09
### Añadido
- **Soporte para PostgreSQL** además de SQL Server: campo `Database` en el perfil, marcas `// [MSSQL]` / `// [PGSQL]`, clase `SqlDialect` (filtros de índices por motor), proveedor Npgsql + `EFCore.NamingConventions` (snake_case), búsquedas con `ILike`, Testcontainers/Respawn para PostgreSQL, docker-compose y Azure Database for PostgreSQL.
- **Versiones futuras de .NET**: campo `TargetFramework` en el perfil, `standards/16-framework-versions.md` (política LTS, piezas dependientes de la versión, adopción y migración), flujo y comando `/upgrade-dotnet`, propiedades `MicrosoftVersion` / `NpgsqlEfVersion` en `Directory.Packages.props` y `verify-standards.py --framework`.
- **Referencias oficiales para la IA**: `ai/references.md` (≈90 enlaces verificados por tema y cómo buscar) y MCP de Microsoft Learn configurado para Claude Code (`.mcp.json`), Cursor (`.cursor/mcp.json`) y VS Code/Copilot (`.vscode/mcp.json`).
- Verificador: matriz perfil × motor, migración `InitialCreate` en cada combinación, siembra de prueba sin depender de `sqlcmd`, pruebas de humo para PostgreSQL (`--smoke-postgresql`).

### Cambiado (incompatible)
- **Concurrencia optimista**: `RowVersion` pasa de `byte[]` (`rowversion`, solo SQL Server) a `Guid` gestionado por el interceptor (`IVersioned`, `IsConcurrencyToken`). Funciona igual en ambos motores. El DTO sigue enviando `rowVersion` como string.
- Sin defaults SQL de fecha (`SYSUTCDATETIME()`): el interceptor asigna las fechas.
- Las plantillas ya no fijan nombres de tabla con `ToTable(...)`: el nombre sale del `DbSet` (y en PostgreSQL pasa a snake_case).

### Migración desde 1.0.0 (proyectos ya creados)
1. Seguir `upgrade-kit` para traer los standards nuevos.
2. En `BaseEntity`, cambiar `RowVersion` a `Guid` e implementar `IVersioned`; en `BaseEntityConfiguration`, `IsConcurrencyToken()` en vez de `IsRowVersion()`; agregar la asignación de `RowVersion` en el interceptor.
3. Actualizar mapeos (`e.RowVersion.ToString()`), validadores (`Guid.TryParse`) y la comparación del service.
4. Crear una migración y revisar el SQL: la columna pasa de `rowversion` a `uniqueidentifier` (inicializar con `NEWID()` en los registros existentes).

## [1.0.0] - 2026-10-09
### Añadido
- Lote 7, verificación real: `scripts/verify/` (`verify-standards.py`, `materialize.py`, pruebas de humo).
  - El código de `standards/` se compila en ambos perfiles en Release, con analizadores, warnings como errores y `dotnet format`.
  - Con `--smoke` se prueba contra SQL Server: 32 pruebas con seguridad y 8 en el perfil público.
  - Job `verify-standards` en CI. `.gitignore` del kit.
- Marca `// [PUB]` (solo sin seguridad) como contraparte de `// [SEC]`.

### Corregido (encontrado por la verificación)
- `LoggingEmailSender` estaba en un standard solo de seguridad, pero se registra en ambos perfiles: movido a `01a`.
- El perfil público no tenía cómo aplicar migraciones al iniciar: nueva clave común `Database:ApplyMigrationsOnStartup` en `Program.cs`; el seeder queda solo para roles y admin.
- Faltaba el `using` de `SystemCurrentUserService` en el perfil público; `AppDbContext` y la configuración de OpenAPI ahora tienen una línea por perfil (`[SEC]` / `[PUB]`).
- Configuraciones EF de Identity separadas en `IdentityConfigurations.cs` (`[SEC]`).
- `traceId` inconsistente en los 404 del framework (`00-…-00`): ahora siempre igual a `X-Trace-Id`.
- Analizadores en Release:
  - `CultureInfo.InvariantCulture` en `Retry-After`.
  - `Repository.Set` pasa a ser propiedad.
  - Nombre de parámetro en `GlobalExceptionHandler`.
  - Reglas ajustadas y documentadas en `standards/14`.
  - Migraciones excluidas del análisis.
- `dotnet format` obligatorio tras generar código: el orden de los `using` depende del nombre del proyecto. Documentado en `standards/14`, `project-init`, `new-entity` y la Definition of Done.

## [0.1.0] - 2026-10-09
### Añadido
- `AGENTS.md` como entrada universal para cualquier IA, y `CLAUDE.md` que lo importa.
- Adaptadores para GitHub Copilot (`.github/copilot-instructions.md`) y Cursor (`.cursor/rules/kit.mdc`).
- `ai/context-packs.md` (qué leer para cada tarea) y `ai/suggestions-catalog.md` (capacidades opcionales con referencias).
- `standards/00`–`07a`, `12`, `13` y `99`, divididos de la guía única anterior, con soporte de perfiles con y sin seguridad (marca `[SEC]`).

- Lote 2: standards `08` (códigos de error), `09` (baseline de seguridad, OWASP API Top 10, headers, API key), `10` (observabilidad: logging, OpenTelemetry, health checks, `X-Trace-Id`), `11` (rendimiento), `14` (estándares de código, `Directory.Build.props`, gestión central de paquetes, `.editorconfig`), `15` (integración con el frontend). `12` (testing con Testcontainers) y `13` (Docker, CI, migraciones, Azure/IIS) reescritos.
- Ajustes transversales: `traceId` y `code` en todo ProblemDetails, claves de validación en camelCase, fechas UTC con `Z`, headers expuestos por CORS, `Retry-After` en 429, límites de Kestrel, health checks y estructura `src/` + `tests/` con `.slnx`.
- `.gitattributes`.
- Lote 3: plantillas de `docs/` (`00-MASTER_CONTEXT` con Perfil del proyecto, `01`–`10`, plantilla de módulo, ADR, runbook, `ai/AI_MEMORY`, `ai/PROJECT_STATUS`). Marcadores de proyecto `{{...}}` e instrucciones para la IA en comentarios `<!-- IA: -->`.
- Ids de capacidades en `ai/suggestions-catalog.md` para el campo `Capabilities` del perfil.
- Lote 4: 9 roles en `ai/roles/` (product-analyst, solution-architect, database-architect, backend-developer, qa-engineer, security-reviewer, devops-engineer, observability-engineer, technical-writer) y sus subagentes en `.claude/agents/` (revisor de seguridad en solo lectura).
- Lote 5: 15 flujos en `ai/workflows/` (project-init con elección de modo y sugerencias proactivas con búsqueda web, new-module, new-entity, new-feature, api-endpoint, database-change, test-generation, code-review, security-review, performance-review, log-analysis, incident-response, record-decision, docs-sync, upgrade-kit) y sus skills en `.claude/skills/` (comandos `/...`).
- Lote 6: `.claude/settings.json` (permisos y hooks), hooks `scripts/hooks/guard-edits.py` (secretos en appsettings, archivos del kit) y `scripts/hooks/build-on-stop.py` (no terminar sin compilar), `scripts/check-kit.py` y workflow `kit-checks`.

### Cambiado
- `12-testing`: los services se prueban contra SQL Server real (Testcontainers); SQLite/InMemory no son compatibles con el modelo.

### Eliminado
- `AI_GUIDE_API_ARCHITECTURE.md`: su contenido completo pasó a `standards/`.


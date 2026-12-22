# NetCore_API_Structure

Kit para que una IA (Claude Code, opencode, Hermes Agent, Cursor, Copilot, Codex, con modelos en la nube o locales) construya **APIs ASP.NET Core** (versión LTS vigente de .NET, hoy .NET 10) con **SQL Server o PostgreSQL**, siempre con la misma arquitectura, de principio a fin: desde la entrevista inicial hasta el código, las pruebas y la documentación.

> Versión **4.3.0** (novedades en `CHANGELOG.md`). Todas las combinaciones (con o sin seguridad × SQL Server o PostgreSQL) se verifican compilando, migrando y probando contra bases reales.

**Stack:** Controllers · services con `Result<T>` · EF Core con Repository + Unit of Work + Specification · FluentValidation · `Program.cs` como índice con `Extensions/` por área · OpenTelemetry · Identity local + JWT (opcional). Sin MediatR ni AutoMapper.

## Empezar en 1 minuto

**Requisitos:** [.NET 10 SDK](https://dotnet.microsoft.com/download) · [Docker Desktop](https://www.docker.com/products/docker-desktop/) (si la base va en un contenedor) · Git (opcional).

```bash
dnx NetCoreApiKit
```

Un asistente paso a paso, como `npm create vue@latest`, pregunta:
- el nombre;
- si la API lleva usuarios con login JWT o es pública;
- la **documentación interactiva** de la API: Scalar o Swagger UI;
- la **llave primaria** de todas las tablas y sus relaciones (`Guid` por defecto, `int` o `long`);
- la base de datos (PostgreSQL o SQL Server) y **dónde está**: un contenedor Docker que crea él mismo, instalada en tu máquina, un servidor o "después". Si la base ya tiene tablas, te las muestra y ofrece respaldarlas o reutilizarlas: **nunca borra datos**;
- los emails y las capacidades extra;
- **dónde guardar los secretos**: user-secrets, variables de entorno o un appsettings local que no se sube a git.

Después genera la solución, copia la guía para IA, prueba la conexión, guarda los secretos, compila, crea la migración y te muestra cómo correrla.

- **Sin preguntas** (IA, CI, scripts): `dnx NetCoreApiKit -- --name MiApi --security --database postgresql --email smtp --db-location docker --yes` (ver `--help`).
- **Visual Studio**: con las plantillas instaladas (el asistente lo hace), *Archivo → Nuevo proyecto → "ASP.NET Core Web API (kit NetCore_API_Structure)"* muestra las mismas opciones.

## Qué patrones usa y por qué

Repository, Onion y "por features" no compiten: cada uno responde una pregunta distinta, y el kit los combina en **un solo proyecto**.

| Patrón | Qué pregunta responde | Dónde se ve |
|---|---|---|
| **Repository + Unit of Work** | ¿Cómo accedo a los datos? | `IRepository<T>` e `IUnitOfWork` en `Application/`, implementados en `Infrastructure/Persistence/` |
| **Capas estilo Onion** | ¿Quién puede depender de quién? | `Domain/` ← `Application/` ← `Infrastructure/` ← `Api/` y `Extensions/` |
| **Por features** | ¿Dónde busco el código de algo? | `Features/Customers/` reúne entidad, contratos, service y controller |

```
Api ──► Infrastructure ──► Application ──► Domain      (dependencias: siempre hacia adentro)
Controller → Service (Result<T>) → IUnitOfWork / IRepository → AppDbContext      (una petición)
```

- **¿Por qué un solo proyecto y no cuatro?** Se navega y se compila más fácil, y para una aplicación única mantenida por una persona o un equipo pequeño da lo mismo. Lo que se pierde es que el compilador impida saltarse una capa; por eso lo comprueban los tests: si `Application` usa algo de `Infrastructure`, o un service recibe el `DbContext`, `dotnet test` falla y dice el archivo y la línea (`LayerDependencyTests`, `ArchitectureTests`).
- **Una concesión a propósito:** la configuración de EF Core de cada entidad vive junto a ella en `Features/`, en vez de en `Infrastructure/`. No es Onion puro, pero crear o cambiar una entidad se hace en una sola carpeta.
- **¿Cuándo separar en proyectos?** Con varios equipos, o si el dominio se comparte entre aplicaciones. Las capas ya están separadas: ver "Variante multi-proyecto" en `standards/01-solution-architecture.md`.

## Qué incluye

| Parte | Para qué sirve |
|---|---|
| `AGENTS.md` | Entrada universal para cualquier IA: stack, reglas, mapa y Definition of Done |
| `CLAUDE.md` | Lo mismo para Claude Code, más cómo usar sus comandos y subagentes |
| Adaptadores por herramienta | Claude Code (`.claude/`), opencode (`.opencode/`, `opencode.json`), Hermes Agent y estándar agentskills.io (`.agents/skills/`), Cursor, Copilot. Funcionan igual con modelos en la nube, locales o privados: `ai/tools-setup.md` |
| `tools/NetCoreApiKit/` | El asistente `dnx NetCoreApiKit` (pasos interactivos o flags) |
| `templates/` | Plantillas `dotnet new`: `kitapi` (la solución completa según el perfil) y `kit-entity` (cada entidad en `Features/{Entities}/`, 4 archivos + test). Son la fuente de verdad del código |
| `standards/` | Las reglas: arquitectura, persistencia, API, autenticación, entidades, testing y despliegue. Cortos y enlazados al código real |
| `ai/implementation-phases.md` | Construcción por fases: qué leer, producir y verificar en cada una, para no cargar todo el kit de una vez |
| `ai/workflows/` | Flujos paso a paso: `project-init`, `new-entity`, `code-review`, `incident-response`… |
| `ai/roles/` | Roles especializados: analista, arquitecto, backend, QA, seguridad, DevOps… |
| `ai/context-packs.md` | Qué archivos leer para cada tarea (ahorra contexto) |
| `ai/suggestions-catalog.md` | Capacidades opcionales que la IA sugiere, con referencias oficiales |
| `ai/references.md` + `.mcp.json` | Documentación oficial para consultar (y MCP de Microsoft Learn para buscarla en vivo) |
| `docs/sources.md` | Tus propias fuentes: pega una página, blog o video y la IA lo revisa cuando el tema coincida |
| `docs/` | Plantillas de la documentación del proyecto, que llena `/project-init` |
| Capacidades opcionales | Analítica de uso (`standards/17`), Nginx (`standards/13a`), API key y las del catálogo de sugerencias |

## Modos de creación
`project-init` empieza siempre preguntando el modo:

1. **Estándar con seguridad**: arquitectura completa + Identity local + JWT + refresh tokens + 2FA + usuarios, roles y permisos.
2. **Estándar sin seguridad**: lo mismo sin autenticación, para APIs públicas. Mantiene rate limiting, validación, CORS y HTTPS.
3. **Entrevista completa**: la IA pregunta por negocio, seguridad, datos, integraciones y despliegue, y ajusta todo a las respuestas.

En los tres modos la IA sugiere de forma proactiva capacidades adicionales (versionado, caché, archivos, jobs…) con referencias actuales.

## Versiones de .NET
`dnx NetCoreApiKit` y **Use this template** crean proyectos para la versión LTS más nueva (hoy .NET 10). Cada versión de .NET tiene su rama (`Net10`, y en el futuro `Net11`, `Net12`…): para otra versión, usa la rama que corresponda.

## Otras formas de crear un proyecto
1. En GitHub, pulsa **Use this template** → **Create a new repository** (o copia el contenido de este repositorio).
2. Abre el repositorio nuevo con tu IA.
3. Pídele que inicialice el proyecto:
   - Claude Code: `/project-init`
   - Otras IAs: "Lee AGENTS.md y ejecuta ai/workflows/project-init.md".
4. Responde la elección de modo y la entrevista, revisa los documentos que genera y aprueba la creación del código.
5. La IA genera la solución con `dotnet new kitapi` y luego avanza **por fases** (una entidad o una capacidad por sesión), dejando el estado en `docs/ai/PROJECT_STATUS.md`.

Sin IA también se puede usar directamente:
```bash
dotnet new install ./templates/api
dotnet new install ./templates/entity
dotnet new kitapi -n MiApi --security true --database postgresql
cd MiApi
dotnet new kit-entity -n Customer --app MiApi --security true --database postgresql
```
Luego: copiar las líneas del comentario `REGISTRO` de `src/MiApi.Api/Features/Customers/Customer.cs` (hasta hacerlo no compila), crear la migración con `dotnet ef migrations add InitialCreate -p src/MiApi.Api -o Infrastructure/Persistence/Migrations` y correr todo con Docker: `cp .env.example .env`, poner claves propias y `docker compose up --build`.

## Cómo seguir trabajando
- Nueva entidad: `/new-entity` (o "sigue ai/workflows/new-entity.md"), que usa `dotnet new kit-entity`.
- Nuevo módulo, endpoint, cambio de BD, revisiones, incidentes: ver la lista de flujos en `AGENTS.md`.

## Actualizar un proyecto existente al kit nuevo
Compara `KIT_VERSION` del proyecto con el de este repositorio y ejecuta `/upgrade-kit`. Solo se actualizan `standards/`, `templates/`, `ai/` y los adaptadores; `docs/` y `src/` del proyecto no se tocan.

## Contribuir
Cómo se mantiene, verifica y publica el kit: `MAINTAINING.md`.

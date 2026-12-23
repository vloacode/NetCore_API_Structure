using Microsoft.EntityFrameworkCore;
#if (!docsSwagger)
using Scalar.AspNetCore;
#endif
#if (useApiKey)
using KitApi.Api.Authentication;
#endif
#if (vueClient && security)
using KitApi.Api.BrowserSessions;
#endif
using KitApi.Api.Middleware;
using KitApi.Extensions;
using KitApi.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);
builder.AddLocalSettings();   // appsettings.{Entorno}.local.json: configuración de esta máquina, no se sube a git

// Límites de Kestrel y sin header "Server" (standards/09).
builder.WebHost.ConfigureKestrel(o =>
{
    o.AddServerHeader = false;
    o.Limits.MaxRequestBodySize = 10 * 1024 * 1024;   // 10 MB; subir solo en endpoints de archivos con [RequestSizeLimit]
});

// ---------- Servicios: cada línea es un área (Extensions/) ----------
builder.Services
    .AddPersistence(builder.Configuration)          // EF Core, Unit of Work, auditoría, health check de la BD
#if (security)
    .AddSecurity(builder.Configuration)                                  // Identity local, JWT, refresh tokens, permisos
#endif
#if (useApiKey)
    .AddApiKeyAuthentication()                      // X-Api-Key para las escrituras (API pública)
#endif
    .AddApplication()                               // validadores + services de Features/ (registro automático)
    .AddApi(builder.Configuration)                  // controllers, ProblemDetails, OpenAPI, CORS, rate limiting
    .AddObservability(builder.Configuration);       // OpenTelemetry

var app = builder.Build();
app.EnsureProductionReady();   // fuera de desarrollo, una configuración insegura no arranca (standards/13)

// ---------- Pipeline HTTP (el orden importa) ----------
if (app.Configuration.GetValue<bool>("ReverseProxy:Enabled"))
    app.UseForwardedHeaders();   // primero: el resto del pipeline (rate limit, logs, HTTPS) ve la IP y el esquema reales

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseTraceIdHeader();                      // X-Trace-Id en cada respuesta (standards/10)
app.UseSecurityHeaders();                    // nosniff, frame, referrer, CSP (standards/09)

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();               // /openapi/v1.json
#if (docsSwagger)
    app.UseSwaggerUI(options =>     // /swagger (lee el mismo documento; no usa el generador de Swashbuckle)
    {
        options.SwaggerEndpoint("/openapi/v1.json", "v1");
        options.EnablePersistAuthorization();
    });
#else
    app.MapScalarApiReference().AllowAnonymous();    // /scalar
#endif
}
else
{
    app.UseHsts();
}

app.UseHttpsRedirection();
#if (vueClient)
app.UseClientApp();                          // cliente Vue compilado (wwwroot): público y antes del rate limiting, cargar la página no gasta cupo
#endif
app.UseCors(ApiExtensions.CorsPolicy);
#if (security || useApiKey)
app.UseAuthentication();
#endif
app.UseRateLimiter();
#if (security || useApiKey)
app.UseAuthorization();
#endif
#if (vueClient && security)
app.UseBrowserSessionAntiforgery();          // CSRF: las escrituras con cookie exigen X-XSRF-TOKEN (standards/09)
#endif
app.UseRequestTimeouts();                    // 504 si un request supera RequestTimeouts:DefaultSeconds (standards/04)

app.MapControllers();
app.MapHealthChecks("/health/live", new() { Predicate = _ => false }).AllowAnonymous();                      // proceso vivo
app.MapHealthChecks("/health/ready", new() { Predicate = c => c.Tags.Contains("ready") }).AllowAnonymous();   // dependencias listas
#if (vueClient)
app.MapClientAppFallback();                  // /clientes/5 → index.html (Vue Router); /api inexistente → 404 JSON
#endif

// ---------- Arranque ----------
// Migraciones al arrancar: solo en desarrollo y tests. En producción van en el pipeline de despliegue (standards/13).
if (app.Configuration.GetValue<bool>("Database:ApplyMigrationsOnStartup"))
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
}

#if (security)
await DatabaseSeeder.SeedAsync(app.Services);   // roles, permisos y admin
#endif
await app.RunAsync();

public partial class Program;   // para WebApplicationFactory en tests de integración

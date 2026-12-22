using Microsoft.Net.Http.Headers;

namespace KitApi.Extensions;

/// <summary>
/// La API sirve el cliente Vue compilado (wwwroot, lo copia `dotnet publish`) desde el mismo origen: sin CORS (ADR del kit, standards/15).
/// En desarrollo, SpaProxy arranca Vite y el navegador usa https://localhost:5173, que reenvía /api a esta API.
/// </summary>
public static class ClientAppExtensions
{
    /// <summary>Rutas que nunca devuelven la app: si no existen, responden 404 en JSON (ProblemDetails).</summary>
    public static readonly string[] ServerPrefixes = ["/api", "/health", "/openapi", "/scalar", "/swagger"];

    /// <summary>Archivos del cliente: los de /assets llevan hash en el nombre y se guardan un año; index.html nunca.</summary>
    public static WebApplication UseClientApp(this WebApplication app)
    {
        app.UseStaticFiles(new StaticFileOptions
        {
            OnPrepareResponse = ctx => ctx.Context.Response.Headers[HeaderNames.CacheControl] =
                ctx.Context.Request.Path.StartsWithSegments("/assets")
                    ? "public, max-age=31536000, immutable"
                    : "no-cache",
        });

        // Un archivo que no existe responde 404 aquí: ningún endpoint lo atiende y la política por defecto daría 401.
        app.Use((context, next) =>
        {
            if (context.GetEndpoint() is not null || !Path.HasExtension(context.Request.Path.Value) || IsServerPath(context.Request.Path))
                return next(context);
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return Task.CompletedTask;
        });
        return app;
    }

    /// <summary>Cualquier otra ruta del navegador (/clientes/5) devuelve index.html y la resuelve Vue Router.</summary>
    public static WebApplication MapClientAppFallback(this WebApplication app)
    {
        app.MapFallback(async context =>
        {
            var path = context.Request.Path;
            var index = app.Environment.WebRootFileProvider.GetFileInfo("index.html");
            if (IsServerPath(path)
                || !HttpMethods.IsGet(context.Request.Method)
                || Path.HasExtension(path.Value)
                || !index.Exists)
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;   // UseStatusCodePages lo convierte en ProblemDetails
                return;
            }

            context.Response.ContentType = "text/html; charset=utf-8";
            context.Response.Headers[HeaderNames.CacheControl] = "no-cache";
            await context.Response.SendFileAsync(index, context.RequestAborted);
        }).AllowAnonymous();   // la app es pública; los datos los protege cada endpoint de /api
        return app;
    }

    private static bool IsServerPath(PathString path)
        => ServerPrefixes.Any(p => path.StartsWithSegments(p, StringComparison.OrdinalIgnoreCase));
}

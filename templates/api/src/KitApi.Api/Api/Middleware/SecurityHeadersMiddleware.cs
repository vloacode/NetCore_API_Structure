namespace KitApi.Api.Middleware;

public static class SecurityHeadersMiddleware
{
    /// <summary>Respuestas JSON: no cargan nada.</summary>
    public const string ApiCsp = "default-src 'none'; frame-ancestors 'none'";
#if (vueClient)

    /// <summary>
    /// Cliente Vue: solo recursos del mismo origen, sin scripts ni estilos inline (Vite no los genera).
    /// <c>data:</c> en imágenes por los íconos SVG que Bootstrap trae dentro de su CSS.
    /// </summary>
    public const string ClientCsp =
        "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; font-src 'self'; connect-src 'self'; " +
        "object-src 'none'; base-uri 'none'; form-action 'self'; frame-ancestors 'none'";
#endif

    /// <summary>Headers mínimos para una API JSON. La CSP estricta no aplica a la pantalla de documentación (solo existe en Development).</summary>
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        var headers = context.Response.Headers;
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        headers["Cross-Origin-Resource-Policy"] = "same-site";

#if (docsSwagger)
        if (!context.Request.Path.StartsWithSegments("/swagger"))
#else
        if (!context.Request.Path.StartsWithSegments("/scalar"))
#endif
#if (vueClient)
            headers.ContentSecurityPolicy = context.Request.Path.StartsWithSegments("/api") ? ApiCsp : ClientCsp;
#else
            headers.ContentSecurityPolicy = ApiCsp;
#endif

        await next();
    });
}

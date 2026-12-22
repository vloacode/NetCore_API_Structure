using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http.Timeouts;
using Microsoft.AspNetCore.HttpOverrides;
using KitApi.Application.Common;
using KitApi.Api.Errors;
using KitApi.Api.Filters;
#if (security)
using KitApi.Api.Controllers;
using KitApi.Api.OpenApi;
#endif

namespace KitApi.Extensions;

public static class ApiExtensions
{
    public const string CorsPolicy = "Default";

    /// <summary>Controllers, JSON, ProblemDetails, OpenAPI, CORS, Forwarded Headers y rate limiting.</summary>
    public static IServiceCollection AddApi(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddControllers(o => o.Filters.Add<ValidationFilter>())
            // JSON amigable para el frontend (standards/15): camelCase (default) + enums como texto.
            .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        // Todo ProblemDetails (excepciones, 404/405 vacíos, etc.) lleva el mismo traceId que el header X-Trace-Id (standards/08).
        // Se sobrescribe a propósito: el framework pone por defecto el traceparent completo ("00-…-00").
        services.AddProblemDetails(o => o.CustomizeProblemDetails = ctx =>
            ctx.ProblemDetails.Extensions["traceId"] = Activity.Current?.TraceId.ToString() ?? ctx.HttpContext.TraceIdentifier);
        services.AddExceptionHandler<GlobalExceptionHandler>();
#if (security)
        services.AddOpenApi(o => o.AddDocumentTransformer<BearerSecuritySchemeTransformer>());
#endif
#if (!security)
        services.AddOpenApi();
#endif

        services.AddCors(o => o.AddPolicy(CorsPolicy, p => p
            .WithOrigins(configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
            .AllowAnyHeader()
            .AllowAnyMethod()
            .WithExposedHeaders("X-Trace-Id", "Retry-After", "Content-Disposition")));   // legibles desde el navegador (standards/15)

        // Detrás de un reverse proxy o balanceador (Nginx, YARP, Azure Front Door…): IP real del cliente y esquema HTTPS.
        // Solo se confía en los proxies declarados; se activa con ReverseProxy:Enabled (standards/13a).
        services.Configure<ForwardedHeadersOptions>(o =>
        {
            o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
            o.ForwardLimit = 1;   // un solo salto de proxy: el cliente no puede falsificar su IP con X-Forwarded-For
            foreach (var proxy in configuration.GetSection("ReverseProxy:KnownProxies").Get<string[]>() ?? [])
                o.KnownProxies.Add(IPAddress.Parse(proxy));
            foreach (var network in configuration.GetSection("ReverseProxy:KnownNetworks").Get<string[]>() ?? [])
                o.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
        });

        // Tiempo máximo por request (504 si se pasa): una consulta lenta no deja la conexión colgada.
        // Un endpoint puede pedir más con [RequestTimeout(milliseconds)] o [DisableRequestTimeout] (por ejemplo, exportaciones).
        services.AddRequestTimeouts(o => o.DefaultPolicy = new RequestTimeoutPolicy
        {
            Timeout = TimeSpan.FromSeconds(configuration.GetValue("RequestTimeouts:DefaultSeconds", 30)),
            TimeoutStatusCode = StatusCodes.Status504GatewayTimeout
        });

        // Límites por minuto y por IP; configurables (los tests de integración los suben en ApiFactory).
        var globalLimit = configuration.GetValue("RateLimiting:GlobalPermitLimit", 100);
#if (security)
        var authLimit = configuration.GetValue("RateLimiting:AuthPermitLimit", 10);
        var refreshLimit = configuration.GetValue("RateLimiting:RefreshPermitLimit", 60);
#endif
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.OnRejected = (context, _) =>
            {
                // La ventana deslizante no informa cuánto falta: se libera cupo cada segmento (1 min / 6 = 10 s).
                if (!context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                    retryAfter = TimeSpan.FromSeconds(10);
                context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                return ValueTask.CompletedTask;
            };

            // Límite global para todos los endpoints. Con sesión (JWT o API key) cuenta por usuario o cliente (claim "sub"):
            // así varios usuarios detrás de la misma IP (oficina, NAT) no se bloquean entre ellos. Sin sesión, por IP.
            o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx => RateLimitPartition.GetFixedWindowLimiter(
                ctx.User.FindFirst("sub")?.Value is { } subject
                    ? "user:" + subject
                    : "ip:" + ClientIpPartition.GetKey(ctx.Connection.RemoteIpAddress),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = globalLimit, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));

#if (security)
            // Límite estricto para los endpoints de Auth. Ventana deslizante: con una fija se podría gastar el cupo
            // al final de un minuto y otra vez al empezar el siguiente (el doble de intentos en segundos).
            o.AddPolicy(RateLimitPolicies.Auth, ctx => RateLimitPartition.GetSlidingWindowLimiter(
                ClientIpPartition.GetKey(ctx.Connection.RemoteIpAddress),
                _ => new SlidingWindowRateLimiterOptions { PermitLimit = authLimit, Window = TimeSpan.FromMinutes(1), SegmentsPerWindow = 6, QueueLimit = 0 }));

            // Renovar la sesión tiene su propio cupo: el cliente lo hace solo, y muchos usuarios detrás de la misma IP
            // (oficina, NAT) agotarían el del login. El refresh token es aleatorio de 64 bytes: no se adivina probando.
            o.AddPolicy(RateLimitPolicies.Refresh, ctx => RateLimitPartition.GetSlidingWindowLimiter(
                ClientIpPartition.GetKey(ctx.Connection.RemoteIpAddress),
                _ => new SlidingWindowRateLimiterOptions { PermitLimit = refreshLimit, Window = TimeSpan.FromMinutes(1), SegmentsPerWindow = 6, QueueLimit = 0 }));
#endif
        });

        return services;
    }
}

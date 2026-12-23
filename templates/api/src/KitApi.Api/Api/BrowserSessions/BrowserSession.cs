using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using KitApi.Application.Features.Auth;
using KitApi.Domain.Common;
using KitApi.Infrastructure.Identity;

namespace KitApi.Api.BrowserSessions;

/// <summary>
/// Sesión del cliente Vue: una cookie HttpOnly que ningún script puede leer, en vez de tokens en el navegador (standards/05).
/// Es la misma sesión de los tokens (<see cref="SessionManager"/>): cerrarla, bloquear al usuario o cambiar la contraseña la corta al instante.
/// Los clientes externos y móviles siguen usando <c>Authorization: Bearer</c>.
/// </summary>
public static class BrowserSession
{
    public const string Scheme = "BrowserSession";
    public const string AntiforgeryHeader = "X-XSRF-TOKEN";

    /// <summary>Solo para probar en local sin certificado (docker compose en http://localhost:8080). En producción no arranca.</summary>
    public const string AllowHttpKey = "Cookies:AllowHttp";

    private const string SelectorScheme = "BearerOrBrowserSession";
    private static readonly HashSet<string> _tokenOnlyClaims =
        [JwtRegisteredClaimNames.Iss, JwtRegisteredClaimNames.Aud, JwtRegisteredClaimNames.Exp, JwtRegisteredClaimNames.Iat, JwtRegisteredClaimNames.Nbf, JwtRegisteredClaimNames.Jti];

    public static IServiceCollection AddBrowserSession(this IServiceCollection services, IConfiguration configuration)
    {
        var allowHttp = configuration.GetValue<bool>(AllowHttpKey);
        void Configure(CookieBuilder cookie, string name)
        {
            // __Host-: el navegador exige Secure, Path=/ y sin Domain; un subdominio no puede plantar la cookie.
            cookie.Name = allowHttp ? $"KitApi.{name}" : $"__Host-KitApi.{name}";
            cookie.SecurePolicy = allowHttp ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
            cookie.HttpOnly = true;
            cookie.SameSite = SameSiteMode.Strict;
            cookie.Path = "/";
        }

        services.AddAntiforgery(o =>
        {
            Configure(o.Cookie, "Antiforgery");
            o.HeaderName = AntiforgeryHeader;
        });

        // Con header Authorization se usa el JWT; sin él, la cookie.
        services.AddAuthentication(SelectorScheme)
            .AddPolicyScheme(SelectorScheme, null, o => o.ForwardDefaultSelector = context =>
                context.Request.Headers.ContainsKey("Authorization") ? JwtBearerDefaults.AuthenticationScheme : Scheme)
            .AddCookie(Scheme, o =>
            {
                Configure(o.Cookie, "Auth");
                o.ExpireTimeSpan = TimeSpan.FromHours(8);   // deslizante; el tope absoluto es Jwt:RefreshTokenDays
                o.SlidingExpiration = true;
                o.Events.OnValidatePrincipal = ValidateAsync;
                // Es una API: responde el código, no redirige a una página de login.
                o.Events.OnRedirectToLogin = context => SetStatus(context, StatusCodes.Status401Unauthorized);
                o.Events.OnRedirectToAccessDenied = context => SetStatus(context, StatusCodes.Status403Forbidden);
            });
        return services;
    }

    /// <summary>Con cookie, toda escritura exige el token antiforgery (CSRF). Con Bearer no hace falta: el navegador no lo envía solo.</summary>
    public static IApplicationBuilder UseBrowserSessionAntiforgery(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        if (!context.User.IsBrowserSession() || await context.RequestServices.GetRequiredService<IAntiforgery>().IsRequestValidAsync(context))
        {
            await next(context);
            return;
        }

        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails =
            {
                Status = StatusCodes.Status400BadRequest,
                Title = AuthErrors.InvalidAntiforgeryToken.Message,
                Extensions = { ["code"] = AuthErrors.InvalidAntiforgeryToken.Code }
            }
        });
    });

    public static bool IsBrowserSession(this ClaimsPrincipal user) => user.Identity?.AuthenticationType == Scheme;

    public static Guid? GetSessionId(this ClaimsPrincipal user)
        => Guid.TryParse(user.FindFirst(ClaimNames.SessionId)?.Value, out var id) ? id : null;

    /// <summary>Guarda la sesión en la cookie. Los tokens no salen del servidor.</summary>
    public static Task SignInBrowserAsync(this HttpContext context, string accessToken)
    {
        context.User = CreatePrincipal(accessToken);
        return context.SignInAsync(Scheme, context.User);
    }

    /// <summary>Los claims del token que acaba de emitir este servidor: la cookie y el JWT llevan siempre los mismos permisos.</summary>
    private static ClaimsPrincipal CreatePrincipal(string accessToken)
        => new(new ClaimsIdentity(
            new JsonWebTokenHandler().ReadJsonWebToken(accessToken).Claims.Where(c => !_tokenOnlyClaims.Contains(c.Type)),
            Scheme, ClaimNames.Subject, ClaimNames.Role));

    private static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        var services = context.HttpContext.RequestServices;
        var sessions = services.GetRequiredService<SessionManager>();
        var ct = context.HttpContext.RequestAborted;

        if (EntityKeys.TryParse(context.Principal?.FindFirst(ClaimNames.Subject)?.Value, out var userId)
            && context.Principal?.GetSessionId() is { } sessionId)
        {
            // Roles y permisos se vuelven a leer con la misma frecuencia que en el JWT.
            var age = services.GetRequiredService<TimeProvider>().GetUtcNow() - context.Properties.IssuedUtc;
            if (age < TimeSpan.FromMinutes(services.GetRequiredService<IOptions<JwtOptions>>().Value.AccessTokenMinutes))
            {
                if (await sessions.IsActiveAsync(userId, sessionId, ct))
                    return;
            }
            else if (await sessions.RenewAccessTokenAsync(userId, sessionId, ct) is { } accessToken)
            {
                context.ReplacePrincipal(CreatePrincipal(accessToken));
                context.ShouldRenew = true;
                return;
            }
        }

        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(Scheme);
    }

    private static Task SetStatus(RedirectContext<CookieAuthenticationOptions> context, int status)
    {
        context.Response.StatusCode = status;
        return Task.CompletedTask;
    }
}

using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using KitApi.Api.BrowserSessions;
using KitApi.Application.Common.Security;
using KitApi.Application.Features.Auth;
using KitApi.Infrastructure.Identity;

namespace KitApi.Api.Controllers;

/// <summary>Quién está conectado y el token que el cliente Vue envía en cada escritura (header X-XSRF-TOKEN).</summary>
public sealed record BrowserSessionDto(UserProfileDto? User, Guid? SessionId, bool TwoFactorRequired, string AntiforgeryToken);

/// <summary>Si RequiresTwoFactor = true, el cliente llama a /api/session/2fa con TwoFactorToken + código.</summary>
public sealed record BrowserLoginResponse(bool RequiresTwoFactor, string? TwoFactorToken);

/// <summary>Login del cliente Vue con cookie. Nunca devuelve tokens de acceso: eso es /api/auth, para clientes externos (standards/05).</summary>
public sealed class SessionController(
    IAuthService auth, IAccountService account, SessionManager sessions, IAntiforgery antiforgery, IConfiguration configuration) : ApiControllerBase
{
    /// <summary>El cliente la llama al abrir la app y después de entrar, salir o activar 2FA.</summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType<BrowserSessionDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        UserProfileDto? user = null;
        if (User.IsBrowserSession())
        {
            var profile = await account.GetProfileAsync(ct);
            if (profile.IsFailure)
                return ToProblem(profile.Error);

            user = profile.Value;
            // Con los permisos de este momento: al activar 2FA, el administrador no espera a la próxima renovación.
            if (await sessions.RenewAccessTokenAsync(user.Id, User.GetSessionId()!.Value, ct) is { } accessToken)
                await HttpContext.SignInBrowserAsync(accessToken);
        }

        return Ok(new BrowserSessionDto(user, User.GetSessionId(), AdminTwoFactor.IsMissing(User, configuration),
            antiforgery.GetAndStoreTokens(HttpContext).RequestToken!));
    }

    [HttpPost]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [ProducesResponseType<BrowserLoginResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken ct)
    {
        var result = await auth.LoginAsync(request, ct);
        if (result.IsFailure)
            return ToProblem(result.Error);

        if (result.Value.Tokens is { } tokens)
            await HttpContext.SignInBrowserAsync(tokens.AccessToken);
        return Ok(new BrowserLoginResponse(result.Value.RequiresTwoFactor, result.Value.TwoFactorToken));
    }

    [HttpPost("2fa")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<IActionResult> LoginTwoFactor(TwoFactorLoginRequest request, CancellationToken ct)
    {
        var result = await auth.LoginWithTwoFactorAsync(request, ct);
        if (result.IsFailure)
            return ToProblem(result.Error);

        await HttpContext.SignInBrowserAsync(result.Value.AccessToken);
        return NoContent();
    }

    [HttpDelete]
    [Authorize]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        if (User.GetSessionId() is { } sessionId)
            await account.RevokeSessionAsync(sessionId, ct);
        await HttpContext.SignOutAsync(BrowserSession.Scheme);
        return NoContent();
    }
}

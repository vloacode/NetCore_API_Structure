using System.Security.Claims;
using KitApi.Application.Common.Security;

namespace KitApi.Api.Authorization;

/// <summary>
/// Un administrador sin 2FA no puede usar sus permisos hasta activarla en su cuenta (standards/05).
/// Security:RequireAdminTwoFactor = false lo desactiva; así viene en Development.
/// </summary>
public static class AdminTwoFactor
{
    /// <summary>Claim que lleva la sesión de un usuario con 2FA activa.</summary>
    public const string ClaimType = "2fa_enabled";

    public static bool IsMissing(ClaimsPrincipal user, IConfiguration configuration)
        => user.IsInRole(AppRoles.Admin)
           && !user.HasClaim(ClaimType, "true")
           && configuration.GetValue("Security:RequireAdminTwoFactor", true);
}

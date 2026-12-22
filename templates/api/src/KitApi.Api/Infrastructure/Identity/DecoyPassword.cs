using Microsoft.AspNetCore.Identity;

namespace KitApi.Infrastructure.Identity;

/// <summary>
/// Hace el mismo trabajo que revisar una contraseña real cuando no hay ninguna que revisar (email inexistente, cuenta
/// bloqueada o sin contraseña): sin esto, la respuesta más rápida delataría esos casos.
/// </summary>
internal static class DecoyPassword
{
    private static readonly AppUser _user = new();
    private static string? _hash;

    public static void Verify(UserManager<AppUser> userManager, string password)
    {
        var hash = LazyInitializer.EnsureInitialized(ref _hash, () => userManager.PasswordHasher.HashPassword(_user, Guid.NewGuid().ToString()));
        _ = userManager.PasswordHasher.VerifyHashedPassword(_user, hash, password);
    }
}

using Microsoft.AspNetCore.Identity;

namespace KitApi.Infrastructure.Identity;

/// <summary>Los errores de Identity que llegan al usuario, en español (los demás los traduce AuthErrors).</summary>
public sealed class SpanishIdentityErrors : IdentityErrorDescriber
{
    public override IdentityError PasswordTooShort(int length) => Create(nameof(PasswordTooShort), $"La contraseña debe tener al menos {length} caracteres.");
    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) => Create(nameof(PasswordRequiresUniqueChars), $"La contraseña debe usar al menos {uniqueChars} caracteres distintos.");
    public override IdentityError PasswordRequiresNonAlphanumeric() => Create(nameof(PasswordRequiresNonAlphanumeric), "La contraseña debe tener un símbolo.");
    public override IdentityError PasswordRequiresDigit() => Create(nameof(PasswordRequiresDigit), "La contraseña debe tener un número.");
    public override IdentityError PasswordRequiresLower() => Create(nameof(PasswordRequiresLower), "La contraseña debe tener una minúscula.");
    public override IdentityError PasswordRequiresUpper() => Create(nameof(PasswordRequiresUpper), "La contraseña debe tener una mayúscula.");

    private static IdentityError Create(string code, string description) => new() { Code = code, Description = description };
}

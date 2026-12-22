using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;
using Shouldly;
using KitApi.Application.Features.Auth;
using KitApi.Extensions;
using KitApi.Infrastructure.Identity;

namespace KitApi.IntegrationTests;

/// <summary>Protecciones que no se notan en el uso normal: si alguna se quita, estos tests fallan (standards/05 y 09).</summary>
[Collection(nameof(ApiCollection))]
public sealed class SecurityHardeningTests(ApiFactory factory) : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();
    public async ValueTask DisposeAsync() => await factory.ResetDatabaseAsync();   // no deja al admin bloqueado para otras clases

    [Fact]
    public async Task Login_LockedAccount_AnswersTheSameAsUnknownEmail()
    {
        var client = factory.CreateClient();
        for (var i = 0; i < 5; i++)
            await LoginAsync(client, TestUsers.AdminEmail, "Incorrecta#123");

        var locked = await LoginAsync(client, TestUsers.AdminEmail, TestUsers.AdminPassword);
        var unknown = await LoginAsync(client, "nadie@test.local", TestUsers.AdminPassword);

        locked.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        unknown.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await CodeAsync(locked)).ShouldBe(await CodeAsync(unknown));
    }

    [Theory]
    [InlineData(TestUsers.AdminEmail)]
    [InlineData("nuevo@test.local")]
    public async Task Register_WeakPassword_FailsWhetherOrNotTheEmailExists(string email)
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/auth/register", new { email, password = "aaaaaaaa" }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

#if (!vueClient)
    [Fact]
    public async Task EndpointWithoutAuthorizationMetadata_IsClosedByDefault()
        => (await factory.CreateClient().GetAsync("/sin-declarar", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
#endif

    [Fact]
    public async Task Logout_InvalidatesTheAccessTokenAlreadyIssued()
    {
        var client = factory.CreateClient();
        var tokens = await SignInAsync(client);
        (await client.GetAsync("/api/account/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        await client.PostAsJsonAsync("/api/auth/logout", new { refreshToken = tokens.RefreshToken }, Ct);

        (await client.GetAsync("/api/account/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Refresh_KeepsThePreviousAccessTokenOfTheSameSession()
    {
        var client = factory.CreateClient();
        var tokens = await SignInAsync(client);

        await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = tokens.RefreshToken }, Ct);

        (await client.GetAsync("/api/account/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Admin_WithoutTwoFactor_CannotUsePermissionsUntilEnablingIt()
    {
        await using var app = factory.WithWebHostBuilder(b => b.UseSetting("Security:RequireAdminTwoFactor", "true"));
        using var client = app.CreateClient();
        var tokens = await SignInAsync(client);

        var denied = await client.GetAsync("/api/users", Ct);
        denied.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await CodeAsync(denied)).ShouldBe("Auth.TwoFactorRequired");
        (await client.GetAsync("/api/account/2fa", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);   // puede activarla

        await EnableTwoFactorAsync();
        var refreshed = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = tokens.RefreshToken }, Ct);
        client.DefaultRequestHeaders.Authorization = new("Bearer", (await refreshed.Content.ReadFromJsonAsync<AuthTokens>(Ct))!.AccessToken);

        (await client.GetAsync("/api/users", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task RecoveryCodes_RequireThePassword()
    {
        var client = factory.CreateClient();
        await SignInAsync(client);
        await EnableTwoFactorAsync();

        var wrong = await client.PostAsJsonAsync("/api/account/2fa/recovery-codes", new { password = "Incorrecta#123" }, Ct);
        var right = await client.PostAsJsonAsync("/api/account/2fa/recovery-codes", new { password = TestUsers.AdminPassword }, Ct);

        (await CodeAsync(wrong)).ShouldBe("Auth.InvalidPassword");
        right.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task PasswordReset_DoesNotRemoveTheLockOfAnAdministrator()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = (await users.FindByEmailAsync(TestUsers.AdminEmail))!;
        await users.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);
        var token = AccountEmails.EncodeToken(await users.GeneratePasswordResetTokenAsync(user));

        var client = factory.CreateClient();
        (await client.PostAsJsonAsync("/api/auth/reset-password", new { email = TestUsers.AdminEmail, token, newPassword = "Nueva#Pass98765" }, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await LoginAsync(client, TestUsers.AdminEmail, "Nueva#Pass98765")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public void Production_WithDevelopmentSettings_ReportsEveryProblem()
    {
        var problems = ProductionReadiness.FindProblems(factory.Services, new ConfigurationBuilder().Build());

        problems.ShouldContain(p => p.StartsWith("AllowedHosts", StringComparison.Ordinal));
        problems.ShouldContain(p => p.StartsWith("DataProtection", StringComparison.Ordinal));
#if (!smtpEmail)
        problems.ShouldContain(p => p.StartsWith("Email", StringComparison.Ordinal));
#endif
    }

    [Fact]
    public static void DataProtectionKeys_WithCertificate_AreEncryptedAndReadableAfterRestart()
    {
        var folder = Directory.CreateTempSubdirectory("kitapi-keys-");
        try
        {
            using var rsa = RSA.Create(2048);
            using var certificate = new CertificateRequest("CN=tests", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
                .CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DataProtection:CertificateBase64"] = Convert.ToBase64String(certificate.Export(X509ContentType.Pkcs12, "clave")),
                ["DataProtection:CertificatePassword"] = "clave"
            }).Build();
            IDataProtector CreateProtector() => new ServiceCollection().AddLogging().AddDataProtection()
                .PersistKeysToFileSystem(folder).ProtectKeysFromConfiguration(configuration)
                .Services.BuildServiceProvider().GetDataProtectionProvider().CreateProtector("test");

            var secret = CreateProtector().Protect("hola");

            CreateProtector().Unprotect(secret).ShouldBe("hola");
            var key = File.ReadAllText(folder.GetFiles("key-*.xml").Single().FullName);
            key.ShouldContain("EncryptedData");
            key.ShouldNotContain("<masterKey");
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password)
        => client.PostAsJsonAsync("/api/auth/login", new { email, password }, Ct);

    private static async Task<AuthTokens> SignInAsync(HttpClient client)
    {
        var response = await LoginAsync(client, TestUsers.AdminEmail, TestUsers.AdminPassword);
        response.EnsureSuccessStatusCode();
        var tokens = (await response.Content.ReadFromJsonAsync<LoginResponse>(Ct))!.Tokens!;
        client.DefaultRequestHeaders.Authorization = new("Bearer", tokens.AccessToken);
        return tokens;
    }

    private static async Task<string?> CodeAsync(HttpResponseMessage response)
        => (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("code").GetString();

    private async Task EnableTwoFactorAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        await users.SetTwoFactorEnabledAsync((await users.FindByEmailAsync(TestUsers.AdminEmail))!, true);
    }
}

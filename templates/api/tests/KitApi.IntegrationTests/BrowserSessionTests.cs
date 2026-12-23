using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using KitApi.Api.BrowserSessions;
using KitApi.Api.Controllers;
using KitApi.Extensions;
using KitApi.Infrastructure.Identity;

namespace KitApi.IntegrationTests;

/// <summary>Sesión del cliente Vue con cookie HttpOnly + token antiforgery (standards/05).</summary>
[Collection(nameof(ApiCollection))]
public sealed class BrowserSessionTests(ApiFactory factory) : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Login_SetsAStrictCookieAndReturnsNoTokens()
    {
        using var client = CreateBrowser();

        var response = await LoginAsync(client);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var cookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("__Host-KitApi.Auth=", StringComparison.Ordinal)).ToLowerInvariant();
        cookie.ShouldContain("httponly");
        cookie.ShouldContain("secure");
        cookie.ShouldContain("samesite=strict");
        (await response.Content.ReadAsStringAsync(Ct)).ShouldNotContain("accessToken", Case.Insensitive);
        (await client.GetAsync("/api/users", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);   // con sus permisos
    }

    [Fact]
    public async Task Write_WithCookie_RequiresTheAntiforgeryToken()
    {
        using var client = CreateBrowser();
        await LoginAsync(client);
        var profile = new { firstName = "Ana" };

        var withoutToken = await client.PutAsJsonAsync("/api/account/me", profile, Ct);
        withoutToken.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await withoutToken.Content.ReadAsStringAsync(Ct)).ShouldContain("Auth.InvalidAntiforgeryToken");

        await UseAntiforgeryAsync(client);
        (await client.PutAsJsonAsync("/api/account/me", profile, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Bearer_StillWorksWithoutAntiforgery()
    {
        using var client = await factory.CreateAdminClientAsync();

        (await client.PutAsJsonAsync("/api/account/me", new { firstName = "Ana" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task InvalidBearer_IsRejectedEvenWithAValidCookie()
    {
        using var client = CreateBrowser();
        await LoginAsync(client);
        client.DefaultRequestHeaders.Authorization = new("Bearer", "no-es-un-token");

        (await client.GetAsync("/api/account/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Logout_InvalidatesACopiedCookie()
    {
        using var client = CreateBrowser();
        var login = await LoginAsync(client);
        var stolen = login.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("__Host-KitApi.Auth=", StringComparison.Ordinal)).Split(';')[0];
        await UseAntiforgeryAsync(client);

        (await client.DeleteAsync("/api/session", Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using var thief = factory.CreateClient(new() { BaseAddress = new("https://localhost"), HandleCookies = false });
        thief.DefaultRequestHeaders.Add("Cookie", stolen);
        (await thief.GetAsync("/api/account/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await GetSessionAsync(client)).User.ShouldBeNull();
    }

    [Fact]
    public async Task ChangePassword_KeepsThisBrowserAndReturnsNoTokens()
    {
        using var client = CreateBrowser();
        using var other = CreateBrowser();
        await LoginAsync(client);
        await LoginAsync(other);
        await UseAntiforgeryAsync(client);

        var response = await client.PostAsJsonAsync("/api/account/change-password",
            new { currentPassword = TestUsers.AdminPassword, newPassword = "Nueva#Pass98765" }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.GetAsync("/api/account/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await other.GetAsync("/api/account/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task TwoFactor_IsAskedBeforeTheCookieAndItsStateReachesTheSession()
    {
        await using var app = factory.WithWebHostBuilder(b => b.UseSetting("Security:RequireAdminTwoFactor", "true"));
        using var client = app.CreateClient(new() { BaseAddress = new("https://localhost") });
        await LoginAsync(client);
        (await GetSessionAsync(client)).TwoFactorRequired.ShouldBeTrue();
        (await client.GetAsync("/api/users", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        string recoveryCode;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var admin = (await users.FindByEmailAsync(TestUsers.AdminEmail))!;
            await users.SetTwoFactorEnabledAsync(admin, true);
            recoveryCode = (await users.GenerateNewTwoFactorRecoveryCodesAsync(admin, 1))!.Single();
        }

        // La sesión abierta recupera sus permisos al volver a leerla, sin entrar de nuevo.
        (await GetSessionAsync(client)).TwoFactorRequired.ShouldBeFalse();
        (await client.GetAsync("/api/users", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        using var second = app.CreateClient(new() { BaseAddress = new("https://localhost") });
        var login = await (await LoginAsync(second)).Content.ReadFromJsonAsync<BrowserLoginResponse>(Ct);
        login!.RequiresTwoFactor.ShouldBeTrue();
        (await second.GetAsync("/api/account/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        await second.PostAsJsonAsync("/api/session/2fa", new { twoFactorToken = login.TwoFactorToken, code = recoveryCode, isRecoveryCode = true }, Ct);
        (await second.GetAsync("/api/users", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ExpiredClaims_AreReadAgainFromTheDatabase()
    {
        var clock = new ShiftedClock();
        await using var app = factory.WithWebHostBuilder(b => b.ConfigureServices(s => s.AddSingleton<TimeProvider>(clock)));
        using var client = app.CreateClient(new() { BaseAddress = new("https://localhost") });
        await LoginAsync(client);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            await users.RemoveFromRoleAsync((await users.FindByEmailAsync(TestUsers.AdminEmail))!, "Admin");
        }

        (await client.GetAsync("/api/users", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        clock.Offset = TimeSpan.FromMinutes(16);

        (await client.GetAsync("/api/users", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public void Production_WithCookiesOverHttp_DoesNotStart()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection([new(BrowserSession.AllowHttpKey, "true")]).Build();

        ProductionReadiness.FindProblems(factory.Services, configuration)
            .ShouldContain(p => p.StartsWith(BrowserSession.AllowHttpKey, StringComparison.Ordinal));
    }

    private HttpClient CreateBrowser() => factory.CreateClient(new() { BaseAddress = new("https://localhost") });

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client)
        => client.PostAsJsonAsync("/api/session", new { email = TestUsers.AdminEmail, password = TestUsers.AdminPassword }, Ct);

    private static async Task<BrowserSessionDto> GetSessionAsync(HttpClient client)
        => (await client.GetFromJsonAsync<BrowserSessionDto>("/api/session", Ct))!;

    private static async Task UseAntiforgeryAsync(HttpClient client)
        => client.DefaultRequestHeaders.Add(BrowserSession.AntiforgeryHeader, (await GetSessionAsync(client)).AntiforgeryToken);

    private sealed class ShiftedClock : TimeProvider
    {
        public TimeSpan Offset { get; set; }
        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + Offset;
    }
}

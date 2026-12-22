using System.Net;
using Microsoft.AspNetCore.Hosting;
using Shouldly;

namespace KitApi.IntegrationTests;

/// <summary>La API sirve el cliente Vue compilado y deja /api para JSON (design/ADR-0001, standards/15).</summary>
[Collection(nameof(ApiCollection))]
public sealed class ClientAppTests(ApiFactory factory) : IDisposable
{
    private readonly string _webRoot = CreateWebRoot();

    /// <summary>Un wwwroot mínimo como el que deja `dotnet publish` (index.html + un asset con hash).</summary>
    private static string CreateWebRoot()
    {
        var root = Directory.CreateTempSubdirectory("kitapi-client-").FullName;
        File.WriteAllText(Path.Combine(root, "index.html"), "<!doctype html><html lang=\"es\"><body><div id=\"app\"></div></body></html>");
        Directory.CreateDirectory(Path.Combine(root, "assets"));
        File.WriteAllText(Path.Combine(root, "assets", "index-abc123.js"), "console.log('ok')");
        return root;
    }

    private HttpClient CreateClient() =>
        factory.WithWebHostBuilder(b => b.UseSetting(WebHostDefaults.WebRootKey, _webRoot)).CreateClient();

    [Theory]
    [InlineData("/")]
    [InlineData("/clientes/5")]
    public async Task BrowserRoute_ReturnsIndexWithStrictCsp(string path)
    {
        var response = await CreateClient().GetAsync(path, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("text/html");
        var csp = response.Headers.GetValues("Content-Security-Policy").Single();
        csp.ShouldContain("script-src 'self'");
        csp.ShouldNotContain("unsafe-inline");
        response.Headers.CacheControl?.NoCache.ShouldBeTrue();
    }

    [Fact]
    public async Task HashedAsset_IsCachedForAYear()
    {
        var response = await CreateClient().GetAsync("/assets/index-abc123.js", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl?.MaxAge.ShouldBe(TimeSpan.FromDays(365));
    }

    [Fact]
    public async Task ClientFiles_DoNotSpendTheRateLimit()
    {
        using var client = factory.WithWebHostBuilder(b => b
            .UseSetting(WebHostDefaults.WebRootKey, _webRoot)
            .UseSetting("RateLimiting:GlobalPermitLimit", "1")).CreateClient();

        for (var i = 0; i < 5; i++)
            (await client.GetAsync("/assets/index-abc123.js", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetAsync("/health/live", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("/api/no-existe")]
    [InlineData("/assets/no-existe.js")]
    public async Task UnknownApiOrFile_Returns404Json_NotTheApp(string path)
    {
        var response = await CreateClient().GetAsync(path, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task ApiResponses_KeepTheJsonCsp()
    {
        var response = await CreateClient().GetAsync("/api/no-existe", TestContext.Current.CancellationToken);

        response.Headers.GetValues("Content-Security-Policy").Single().ShouldBe("default-src 'none'; frame-ancestors 'none'");
    }

    public void Dispose() => Directory.Delete(_webRoot, recursive: true);
}

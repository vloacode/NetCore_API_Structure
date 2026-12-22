using System.Net;
#if (security)
using System.Net.Http.Json;
#endif
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using KitApi.Application.Common;

namespace KitApi.IntegrationTests;

/// <summary>Rate limiting (standards/09) con límites bajos y la IP del cliente simulada por header.</summary>
[Collection(nameof(ApiCollection))]
public sealed class RateLimitingTests(ApiFactory factory)
{
    private const string IpHeader = "X-Test-Ip";

    [Theory]
    [InlineData("203.0.113.7", "203.0.113.7")]
    [InlineData("::ffff:203.0.113.7", "203.0.113.7")]
    [InlineData("2001:db8:1:2:aaaa::1", "2001:db8:1:2::/64")]
    [InlineData("2001:db8:1:2:bbbb::9", "2001:db8:1:2::/64")]
    [InlineData("2001:db8:1:3::1", "2001:db8:1:3::/64")]
    public static void PartitionKey_GroupsIpv6By64(string address, string expected)
        => ClientIpPartition.GetKey(IPAddress.Parse(address)).ShouldBe(expected);

    [Fact]
    public async Task Global_SameIpv6Block_SharesTheLimit()
    {
        await using var app = WithLimit("RateLimiting:GlobalPermitLimit", 2);
        using var client = app.CreateClient();

        (await GetAsync(client, "2001:db8::1")).ShouldNotBe(HttpStatusCode.TooManyRequests);
        (await GetAsync(client, "2001:db8::2")).ShouldNotBe(HttpStatusCode.TooManyRequests);
        (await GetAsync(client, "2001:db8::3")).ShouldBe(HttpStatusCode.TooManyRequests);
        (await GetAsync(client, "2001:db8:0:1::1")).ShouldNotBe(HttpStatusCode.TooManyRequests);
    }
#if (security)

    [Fact]
    public async Task Login_OverTheLimit_Returns429WithoutBlockingRefresh()
    {
        await using var app = WithLimit("RateLimiting:AuthPermitLimit", 2);
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add(IpHeader, "203.0.113.7");

        (await LoginAsync(client)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await LoginAsync(client)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var rejected = await LoginAsync(client);
        var refresh = await RefreshAsync(client);

        rejected.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        rejected.Headers.RetryAfter!.Delta!.Value.ShouldBeGreaterThan(TimeSpan.Zero);
        refresh.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Refresh_OverItsOwnLimit_Returns429()
    {
        await using var app = WithLimit("RateLimiting:RefreshPermitLimit", 1);
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add(IpHeader, "203.0.113.7");

        (await RefreshAsync(client)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await RefreshAsync(client)).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client)
        => client.PostAsJsonAsync("/api/auth/login", new { email = "nadie@test.local", password = "Incorrecta#123" }, TestContext.Current.CancellationToken);

    private static Task<HttpResponseMessage> RefreshAsync(HttpClient client)
        => client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = "no-existe" }, TestContext.Current.CancellationToken);
#endif

    private WebApplicationFactory<Program> WithLimit(string key, int limit) => factory.WithWebHostBuilder(builder =>
    {
        builder.UseSetting(key, limit.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.ConfigureTestServices(services => services.AddSingleton<IStartupFilter, TestClientIp>());
    });

    private static async Task<HttpStatusCode> GetAsync(HttpClient client, string ip)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health/live");
        request.Headers.Add(IpHeader, ip);
        return (await client.SendAsync(request, TestContext.Current.CancellationToken)).StatusCode;
    }

    private sealed class TestClientIp : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                context.Connection.RemoteIpAddress = IPAddress.Parse(context.Request.Headers[IpHeader].ToString());
                return nextMiddleware(context);
            });
            next(app);
        };
    }
}

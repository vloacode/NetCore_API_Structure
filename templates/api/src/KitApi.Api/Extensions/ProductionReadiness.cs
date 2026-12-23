#if (security)
#if (vueClient)
using KitApi.Api.BrowserSessions;
#endif
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Options;
using KitApi.Application.Abstractions.Services;
using KitApi.Infrastructure.Email;
#endif

namespace KitApi.Extensions;

/// <summary>Valores cómodos para desarrollar que serían un hueco publicados: fuera de Development y Testing el arranque falla.</summary>
public static class ProductionReadiness
{
    /// <summary>Lanza una sola excepción con todo lo que falta configurar (standards/13).</summary>
    public static void EnsureProductionReady(this WebApplication app)
    {
        if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing"))
            return;

        var problems = FindProblems(app.Services, app.Configuration);
        if (problems.Count > 0)
            throw new InvalidOperationException(
                $"Configuración insegura para el entorno {app.Environment.EnvironmentName} (standards/13):{Environment.NewLine}- "
                + string.Join(Environment.NewLine + "- ", problems));
    }

    public static IReadOnlyList<string> FindProblems(IServiceProvider services, IConfiguration configuration)
    {
        var problems = new List<string>();

        var hosts = (configuration["AllowedHosts"] ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (hosts.Length == 0 || hosts.Contains("*"))
            problems.Add("AllowedHosts: indicar los dominios reales, por ejemplo \"midominio.com;localhost\" (localhost lo usa el healthcheck del contenedor).");
#if (security)

        using var scope = services.CreateScope();
        if (scope.ServiceProvider.GetRequiredKeyedService<IEmailSender>(QueuedEmailSender.TransportKey) is LoggingEmailSender)
            problems.Add("Email: LoggingEmailSender escribe en el log los enlaces con token. Registrar un envío real en PersistenceExtensions (--email smtp).");

        if (services.GetRequiredService<IOptions<KeyManagementOptions>>().Value.XmlEncryptor is null)
            problems.Add("DataProtection: las llaves quedarían sin cifrar en la base. Configurar DataProtection:CertificatePath o CertificateBase64.");
#if (vueClient)

        if (configuration.GetValue<bool>(BrowserSession.AllowHttpKey))
            problems.Add($"{BrowserSession.AllowHttpKey}: la cookie de sesión viajaría sin HTTPS. Quitarlo; solo sirve para probar en local.");
#endif
#endif

        return problems;
    }
}

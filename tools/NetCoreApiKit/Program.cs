using System.Reflection;
using System.Text;
using NetCoreApiKit;
using Spectre.Console;
using Spectre.Console.Cli;

Console.OutputEncoding = Encoding.UTF8;

// Salida redirigida (CI, scripts, IA): algunos entornos reportan un ancho de consola de 0-1 columnas y Spectre
// recortaría todo a "…". Con un ancho fijo los mensajes salen completos y se pueden buscar en el log.
if (Console.IsOutputRedirected || AnsiConsole.Profile.Width < 40)
    AnsiConsole.Profile.Width = 120;

var app = new CommandApp<CreateCommand>();
app.Configure(config =>
{
    config.SetApplicationName("netcoreapi-kit");
    config.SetApplicationVersion(Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.0.0");
    config.AddExample("--name", "MiApi", "--security", "--database", "postgresql", "--email", "smtp", "--db-location", "docker", "--yes");
});
return await app.RunAsync(args);

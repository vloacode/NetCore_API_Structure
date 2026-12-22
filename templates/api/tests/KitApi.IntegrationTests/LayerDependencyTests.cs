using System.Text.RegularExpressions;
using Shouldly;
using KitApi.Domain.Common;

namespace KitApi.IntegrationTests;

/// <summary>
/// La dirección de dependencias (estilo Onion) dentro de un solo proyecto: Domain ← Application ← Infrastructure ← Api.
/// En una solución de varios proyectos lo impide el compilador; aquí lo comprueban estos tests leyendo el código fuente
/// (standards/01). También buscan APIs prohibidas en todo el proyecto. No usan base de datos.
/// </summary>
public sealed class LayerDependencyTests
{
    private static readonly string _root = typeof(BaseEntity).Namespace![..^".Domain.Common".Length];
    private static readonly string _source = FindSource();

    [Theory]
    // Domain: negocio puro. No conoce otras capas, ni EF Core, ni ASP.NET Core.
    [InlineData("Domain", "Application|Infrastructure|Features|Api|Extensions", "Microsoft.EntityFrameworkCore|Microsoft.AspNetCore")]
    // Application: define contratos (IRepository, IEmailSender...) y no sabe quién los implementa.
    // Única excepción: Microsoft.EntityFrameworkCore.Query, por los setters de ExecuteUpdateAsync en IRepository.
    [InlineData("Application", "Infrastructure|Features|Api|Extensions", @"Microsoft.EntityFrameworkCore(?!\.Query\b)|Microsoft.AspNetCore")]
    // Infrastructure implementa esos contratos y no conoce la capa web.
    [InlineData("Infrastructure", "Api|Extensions", null)]
    public static void Layer_DoesNotDependOnOuterLayers(string layer, string forbiddenLayers, string? forbiddenLibraries)
    {
        var pattern = $@"\b{Regex.Escape(_root)}\.({forbiddenLayers})\b" + (forbiddenLibraries is null ? "" : $@"|\b({forbiddenLibraries})");

        Find(layer, "*.cs", pattern).ShouldBeEmpty($"{layer} depende de una capa de afuera: mover el tipo compartido a Application o definir ahí una interfaz");
    }

    [Fact]
    public static void FeatureServices_DoNotUseInfrastructure()
        => Find("Features", "*Service.cs", $@"\b{Regex.Escape(_root)}\.(Infrastructure|Api|Extensions)\b")
            .ShouldBeEmpty("un service usa las interfaces de Application (IUnitOfWork, IRepository...), no su implementación");

    [Fact]
    public static void Layers_AreNotImportedGlobally()
        => Find("", "*.cs", $@"^\s*global using (static )?{Regex.Escape(_root)}\.")
            .ShouldBeEmpty("un global using de una capa oculta las dependencias que estos tests comprueban");

    [Fact]
    public static void RawSql_IsAlwaysParameterized()
        => Find("", "*.cs", @"\b(FromSqlRaw|SqlQueryRaw|ExecuteSqlRaw(Async)?)\b")
            .ShouldBeEmpty("usar FromSqlInterpolated, SqlQuery o ExecuteSqlInterpolated: convierten los valores en parámetros");

    [Fact]
    public static void Clock_IsInjected()
        => Find("", "*.cs", @"\bDateTime(Offset)?\.(Now|UtcNow|Today)\b")
            .ShouldBeEmpty("usar TimeProvider: fechas en UTC y tests con reloj controlado");

    /// <summary>Líneas de código (sin comentarios ni migraciones) que cumplen el patrón, como "archivo:línea  código".</summary>
    private static List<string> Find(string folder, string files, string pattern)
    {
        var directory = Path.Combine(_source, folder);
        if (!Directory.Exists(directory))   // Features no existe hasta crear la primera entidad
            return [];

        return Directory.EnumerateFiles(directory, files, SearchOption.AllDirectories)
            .Select(path => (Path: path, Relative: Path.GetRelativePath(_source, path).Replace('\\', '/')))
            .Where(f => !Regex.IsMatch(f.Relative, "(^|/)(bin|obj|Migrations)/"))
            .SelectMany(f => File.ReadLines(f.Path).Select((text, index) => (f.Relative, Text: text.Trim(), Line: index + 1)))
            .Where(l => !l.Text.StartsWith("//", StringComparison.Ordinal) && Regex.IsMatch(l.Text, pattern))
            .Select(l => $"{l.Relative}:{l.Line}  {l.Text}")
            .ToList();
    }

    private static string FindSource()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var source = Path.Combine(directory.FullName, "src", "KitApi.Api");
            if (Directory.Exists(source))
                return source;
        }
        throw new InvalidOperationException("No se encontró src/KitApi.Api: estos tests leen el código fuente y se corren desde la solución.");
    }
}

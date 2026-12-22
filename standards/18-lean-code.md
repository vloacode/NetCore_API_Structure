# Código corto y rápido

> **Aplica a:** Todos los perfiles. Leer **antes de escribir cualquier código C#**.  
> **Propósito:** Que la IA escriba poco código, siempre con la misma forma, y que no desperdicie memoria ni CPU.  
> Consultas a la base de datos: `standards/11`. Índice general: `standards/00-INDEX.md`

## 1. Escribir menos
1. **Solo lo que se pidió.** Nada de métodos, parámetros, opciones ni endpoints "por si acaso".
2. **Copiar la forma que ya existe.** Antes de escribir un service, abrir uno de `Features/` y seguir su estructura.
3. **Un método hace una cosa.** Lo normal son 3 a 15 líneas. Si pasa de 10 caminos (`if`, `case`, `&&`, `??`, bucles), en `Features/` **no compila en Release** (CA1502).
4. **Guardas y retorno temprano**, sin `else` ni `if` anidados.
5. **Sin capas nuevas**: ni helpers, ni clases base, ni interfaces con una sola implementación (salvo `I{Entity}Service`). Se extrae a la **tercera** repetición, no antes.
6. **Sin `try/catch` en services ni controllers**: lo inesperado lo atiende el manejador global; lo esperado es un `Result`.
7. **Sin comentarios que repiten el código.** Solo el porqué.

| Antes de escribirlo, usar lo que ya hay |
|---|
| Paginar → `PagedListAsync` · Filtros opcionales → `PredicateBuilder.AndIf` · Existe → `AnyAsync` |
| Errores → `{Entity}Errors` · Fecha → `TimeProvider` · Usuario → `ICurrentUserService` · Validar → `AbstractValidator` |

```csharp
// ❌ 14 líneas, una excepción como flujo y un else de más
public async Task<Result<OrderDto>> GetByIdAsync(EntityKey id, CancellationToken ct)
{
    try
    {
        var order = await _repo.FirstOrDefaultAsync(new OrderByIdSpec(id), OrderMappings.Projection, ct);
        if (order != null) { return Result.Success(order); }
        else { throw new Exception("No existe"); }
    }
    catch (Exception) { return OrderErrors.NotFound(id); }
}

// ✅ 2 líneas
public async Task<Result<OrderDto>> GetByIdAsync(EntityKey id, CancellationToken ct)
{
    var dto = await _repo.FirstOrDefaultAsync(new OrderByIdSpec(id), OrderMappings.Projection, ct);
    return dto is null ? OrderErrors.NotFound(id) : dto;
}
```

## 2. Escoger la colección
| Necesito | Usar |
|---|---|
| Recorrer, mantener el orden o devolver una lista | `List<T>` |
| Buscar por clave **varias veces** | `Dictionary<K,V>` (`ToDictionary`) |
| Agrupar hijos por padre | `ToLookup` |
| Solo saber si existe, o quitar repetidos | `HashSet<T>` |
| Tabla fija que se llena una vez al arrancar, con decenas de claves o más | `static readonly FrozenDictionary` / `FrozenSet` |
| Compartida entre peticiones y con escrituras | `ConcurrentDictionary`, o `HybridCache` si vence |

- **Una sola búsqueda no justifica un diccionario**: construirlo cuesta más que recorrer la lista una vez.
- **`Frozen*` nunca dentro de una petición**: se lee rápido, pero se construye unas 4 veces más lento que un `Dictionary`. Con 5 claves fue incluso más lento de leer que una lista.
- Si los datos están en la base, **se cruzan en la base** (proyección con join), no en memoria.

```csharp
// ❌ Recorre todos los pagos por cada orden: con 1,000 órdenes, 3 millones de vueltas
foreach (var order in orders)
    order.Paid = payments.Where(p => p.OrderId == order.Id).Sum(p => p.Amount);

// ✅ Agrupa una vez y busca directo
var paymentsByOrder = payments.ToLookup(p => p.OrderId);
foreach (var order in orders)
    order.Paid = paymentsByOrder[order.Id].Sum(p => p.Amount);
```

## 3. No crear basura para el garbage collector
1. **Un solo `ToList()`, al final.** Cada `ToList` intermedio copia la lista entera.
2. **Capacidad cuando se conoce**: `new List<T>(source.Count)`. O `Select(...).ToList()`, que ya la calcula.
3. **Nunca `+=` de texto en un bucle**: `string.Join` o `StringBuilder`.
4. **Comparar texto** con `StringComparison.OrdinalIgnoreCase`, no con `ToLower()`. (En consultas EF: `standards/11`.)
5. **Las excepciones no son flujo normal**: `TryParse`, `TryGetValue`, `Result`.
6. **Archivos y respuestas grandes, con `Stream`**, nunca enteros en un `byte[]` o `string`. Desde 85,000 bytes el objeto va a una zona de memoria que solo limpia la recolección más costosa.
7. **`static readonly`** para lo que no cambia: `JsonSerializerOptions`, `[GeneratedRegex]`, `SearchValues`, arreglos constantes.
8. **Nada estático que crezca sin límite**: es una fuga de memoria. Para guardar datos, `HybridCache` con vencimiento.

## 4. Lo que .NET 10 ya hace solo (no "optimizarlo" a mano)
- Arreglos pequeños, enumeradores y lambdas que no salen del método pueden quedarse en la pila, sin garbage collector.
- `foreach` sobre una lista vista como `IEnumerable<T>` ya casi no cuesta. No cambiar por `for` por velocidad.
- **`Span<T>`, `stackalloc`, `ArrayPool`, `struct` a medida y `unsafe` están prohibidos en `Features/`** salvo que una medición lo justifique (`ai/workflows/performance-review.md`). Hacen el código más largo y ahí casi nunca se nota: lo lento es la base de datos.

## 5. Qué se comprueba solo
En Release y en la CI son **errores** (`.editorconfig`): `Count() > 0` (CA1827), `ContainsKey` + indexador (CA1854), recorrer dos veces un `IEnumerable` (CA1851), `ToLower() ==` (CA1862), bloquear código async (CA1849), `JsonSerializerOptions` por llamada (CA1869), arreglos constantes repetidos (CA1861), métodos enredados (CA1502) y otras. **Se corrige el código; no se apaga la regla.**
No lo detecta el compilador, hay que mirarlo: `Where` dentro de un `foreach`, `+=` de texto en bucles, `ToList` intermedios y código que nadie pidió.

## Medido en .NET 10
BenchmarkDotNet, corrida corta en una máquina de 2 núcleos; importa la proporción, no el número exacto.

| Caso | Mal | Bien |
|---|---|---|
| Cruzar 1,000 padres con 3,000 hijos | `Where` en el bucle: 8.7 ms | `ToLookup`: 0.13 ms (67×, con 50% más de memoria) |
| El mismo cruce con 10 padres | 1.6 µs | 1.1 µs (casi igual) |
| Buscar 1 entre 1,000 | `FirstOrDefault`: 390 ns | `Dictionary`: 2.3 ns, pero construirlo cuesta 11,000 ns |
| Unir 1,000 textos | `+=`: 653 µs y 4.8 MB | `string.Join`: 4.8 µs y 10 KB |
| Tres `ToList` o uno (1,000 elementos) | 11.9 µs y 24 KB | 7.5 µs y 8 KB |
| Comparar sin mayúsculas | `ToLower()`: 45 ns y 80 B | `OrdinalIgnoreCase`: 4 ns y 0 B |

## Checklist antes de entregar
- [ ] ¿Puedo borrar algo y sigue cumpliendo lo pedido? Borrarlo.
- [ ] Cada método se entiende de un vistazo y se parece a los que ya existen.
- [ ] Ningún `Where`, `First` o `Any` sobre una lista dentro de un bucle.
- [ ] Un solo `ToList` por cadena; ningún texto armado con `+=` en un bucle.
- [ ] `dotnet build -c Release` sin errores.

## Fuentes
Microsoft: [mejoras de rendimiento en .NET 10](https://devblogs.microsoft.com/dotnet/performance-improvements-in-net-10) · [buenas prácticas de ASP.NET Core](https://learn.microsoft.com/aspnet/core/fundamentals/best-practices) · [memoria y GC](https://learn.microsoft.com/aspnet/core/performance/memory) · [consultas eficientes en EF Core](https://learn.microsoft.com/ef/core/performance/efficient-querying) · [reglas CA de rendimiento](https://learn.microsoft.com/dotnet/fundamentals/code-analysis/quality-rules/performance-warnings). Comunidad: [guía async de David Fowler](https://github.com/davidfowl/AspNetCoreDiagnosticScenarios/blob/master/AsyncGuidance.md) · [BlazingFastDotnet](https://github.com/EgorBo/BlazingFastDotnet/blob/main/SKILL.md).

namespace KitApi.Infrastructure.Identity;

/// <summary>
/// Tiempo mínimo de las respuestas que no deben delatar si un email existe (login fallido, registro, recuperación):
/// con un email real hay más consultas y escrituras, y sin este piso la diferencia se puede medir.
/// </summary>
internal static class ResponseTimeFloor
{
    private static readonly TimeSpan _minimum = TimeSpan.FromMilliseconds(500);

    /// <summary>Espera lo que falte para el mínimo desde <paramref name="startedAt"/> (<see cref="TimeProvider.GetTimestamp"/>).</summary>
    public static async Task WaitAsync(TimeProvider clock, long startedAt, CancellationToken ct)
    {
        var remaining = _minimum - clock.GetElapsedTime(startedAt);
        if (remaining > TimeSpan.Zero)
            await Task.Delay(remaining, ct);
    }
}

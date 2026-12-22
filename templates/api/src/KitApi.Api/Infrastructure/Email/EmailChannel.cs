using System.Threading.Channels;
using KitApi.Application.Abstractions.Services;

namespace KitApi.Infrastructure.Email;

public sealed record QueuedEmail(string To, string Subject, string HtmlBody);

/// <summary>Cola en memoria de emails por enviar. Si un email no puede perderse, usar outbox (ai/suggestions-catalog.md).</summary>
public sealed class EmailChannel
{
    private readonly Channel<QueuedEmail> _channel = Channel.CreateBounded<QueuedEmail>(1000);

    public bool TryEnqueue(QueuedEmail email) => _channel.Writer.TryWrite(email);
    public void Complete() => _channel.Writer.TryComplete();
    public IAsyncEnumerable<QueuedEmail> ReadAllAsync(CancellationToken ct) => _channel.Reader.ReadAllAsync(ct);
}

/// <summary>
/// El <see cref="IEmailSender"/> que usa la aplicación: encola y responde enseguida. Si el request esperara al servidor
/// de correo, tardaría más cuando el email existe y el tiempo de respuesta lo delataría (login, registro, recuperación).
/// </summary>
public sealed class QueuedEmailSender(EmailChannel queue, ILogger<QueuedEmailSender> logger) : IEmailSender
{
    /// <summary>Clave del envío real (SMTP, log…), que ejecuta <see cref="EmailDispatcher"/>.</summary>
    public const string TransportKey = "transport";

    public Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default)
    {
        if (!queue.TryEnqueue(new QueuedEmail(to, subject, htmlBody)))
            logger.LogError("Cola de emails llena o cerrada: se descartó \"{Subject}\"", subject);
        return Task.CompletedTask;
    }
}

/// <summary>Envía los emails de la cola en segundo plano. Al apagar, termina los pendientes dentro del plazo de cierre.</summary>
public sealed class EmailDispatcher(EmailChannel queue, IServiceScopeFactory scopes, ILogger<EmailDispatcher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var email in queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var transport = scope.ServiceProvider.GetRequiredKeyedService<IEmailSender>(QueuedEmailSender.TransportKey);
                await transport.SendAsync(email.To, email.Subject, email.HtmlBody, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "No se pudo enviar el email \"{Subject}\"", email.Subject);
            }
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        queue.Complete();
        if (ExecuteTask is not null)
            await Task.WhenAny(ExecuteTask, Task.Delay(Timeout.Infinite, cancellationToken));
        await base.StopAsync(cancellationToken);
    }
}

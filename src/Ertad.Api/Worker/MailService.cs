using System.Net;
using System.Net.Mail;
using Ertad.Config;
using Ertad.Data;
using Ertad.Flow;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Ertad.Worker;

/// <summary>Sends the messages to suppliers, if the admin set up email and demo is off. Outside the writer lock, because a mail server can be slow.</summary>
public sealed class MailService(IServiceScopeFactory scopes, Writer writer, AppClock clock, IOptions<EmailOptions> options, ILogger<MailService> log) : BackgroundService
{
    /// <summary>Minutes to the next try. After the last one the message is Failed.</summary>
    private static readonly int[] Again = [5, 30];

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!options.Value.IsSetUp)
            return;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await SendDueAsync(ct);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                log.LogError(e, "Sending messages failed.");
            }
            await Task.Delay(TimeSpan.FromSeconds(20), ct);
        }
    }

    public async Task SendDueAsync(CancellationToken ct = default)
    {
        var email = options.Value;
        if (!email.IsSetUp)
            return;
        foreach (var message in await DueAsync(ct))
        {
            string? error = null;
            try
            {
                using var client = new SmtpClient(email.Host, email.Port) { EnableSsl = email.Tls };
                if (email.User is not null)
                    client.Credentials = new NetworkCredential(email.User, email.Password);
                using var mail = new MailMessage(email.From!, message.ToEmail!, message.Subject, message.Body);
                await client.SendMailAsync(mail, ct);
            }
            catch (Exception e) when (e is SmtpException or FormatException or InvalidOperationException or ArgumentException)
            {
                log.LogWarning("Message {Id} was not sent: {Error}", message.Id, e.GetType().Name);
                error = e.InnerException is { } inner ? $"{e.Message} {inner.Message}" : e.Message;
            }
            await writer.RunAsync(Actor.Time, async work =>
            {
                var row = await work.Db.Messages.SingleAsync(m => m.Id == message.Id, ct);
                if (row.State != MessageState.Waiting)
                    return;
                row.Error = error;
                if (error is null)
                    (row.State, row.SentAt, row.NextTryAt) = (MessageState.Sent, work.Now, null);
                else if (row.Tries < Again.Length)
                    row.NextTryAt = work.Now.AddMinutes(Again[row.Tries]);
                else
                    (row.State, row.NextTryAt) = (MessageState.Failed, null);
                row.Tries++;
            });
        }
    }

    private async Task<List<Message>> DueAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDb>();
        var now = clock.GetUtcNow();
        return await db.Settings.AnyAsync(s => s.IsDemo, ct) ? []
            : await db.Messages.AsNoTracking().Where(m => m.State == MessageState.Waiting && m.NextTryAt <= now).OrderBy(m => m.Id).ToListAsync(ct);
    }
}

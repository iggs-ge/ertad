using System.Net;
using System.Net.Sockets;
using System.Text;
using Ertad.Config;
using Ertad.Contract;
using Ertad.Data;
using Ertad.Flow;
using Ertad.Views;
using Ertad.Worker;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Ertad.Tests.Worker;

/// <summary>A mail server on 127.0.0.1 that only this test talks to. It accepts every message, or refuses each sender.</summary>
public sealed class FakeSmtp : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    private readonly List<string> _received = [];

    public FakeSmtp()
    {
        _listener.Start();
        _ = Task.Run(ServeAsync);
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;
    public bool Refuse { get; set; }
    public int Connections { get; private set; }

    public List<string> Received
    {
        get
        {
            lock (_received)
                return [.. _received];
        }
    }

    private async Task ServeAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(_stop.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            Connections++;
            using (client)
                await TalkAsync(client.GetStream());
        }
    }

    private async Task TalkAsync(NetworkStream stream)
    {
        using var reader = new StreamReader(stream, Encoding.ASCII);
        await using var writer = new StreamWriter(stream, Encoding.ASCII) { NewLine = "\r\n", AutoFlush = true };
        await writer.WriteLineAsync("220 fake.test ready");
        while (await reader.ReadLineAsync() is { } line)
        {
            var command = line.Split(' ')[0].ToUpperInvariant();
            switch (command)
            {
                case "MAIL" when Refuse:
                    await writer.WriteLineAsync("550 not today");
                    break;
                case "DATA":
                    await writer.WriteLineAsync("354 go on");
                    var body = new StringBuilder();
                    while (await reader.ReadLineAsync() is { } data && data != ".")
                        body.AppendLine(data);
                    lock (_received)
                        _received.Add(body.ToString());
                    await writer.WriteLineAsync("250 kept");
                    break;
                case "QUIT":
                    await writer.WriteLineAsync("221 bye");
                    return;
                default:
                    await writer.WriteLineAsync("250 ok");
                    break;
            }
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        _listener.Stop();
    }
}

/// <summary>TECHNICAL.md 11 and 19, Email: the outbox with email set up, against a local fake server, never a real one.</summary>
public class EmailTests(TestDatabase database) : FlowTest(database)
{
    private readonly FakeSmtp _smtp = new();

    protected override void SetEmail(EmailOptions email)
    {
        (email.Host, email.Port, email.From, email.Tls) = ("127.0.0.1", _smtp.Port, "ertad@example.invalid", false);
    }

    private MailService Mail() => new(Services.GetRequiredService<IServiceScopeFactory>(), Writer, AppClock, Services.GetRequiredService<IOptions<EmailOptions>>(),
        NullLogger<MailService>.Instance);

    private async Task<Message> Tell(Seller seller)
    {
        await Run(Actor.Time, work => work.Supplier(seller.Id, NotificationKind.OrderToAccept, null, "Accept: Potatoes", "Potatoes, Green Hill: accept by Tue 22 Dec, 08:02.", "/supplier/orders/12"));
        await using var db = Db();
        return await db.Messages.AsNoTracking().OrderByDescending(m => m.Id).FirstAsync();
    }

    private async Task<Message> Now(Message message)
    {
        await using var db = Db();
        return await db.Messages.AsNoTracking().SingleAsync(m => m.Id == message.Id);
    }

    [Fact]
    public async Task A_message_is_sent_once_with_a_path_and_no_token()
    {
        var seller = await Supplier("Mail Farm");
        var message = await Tell(seller);
        Assert.Equal(MessageState.Waiting, message.State);
        await Mail().SendDueAsync();
        await Mail().SendDueAsync();
        message = await Now(message);
        Assert.Equal((MessageState.Sent, 1), (message.State, message.Tries));
        var body = Assert.Single(_smtp.Received);
        Assert.Contains("/supplier/orders/12", body);
        Assert.DoesNotContain("token", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Three_failures_make_the_message_failed_and_a_case()
    {
        _smtp.Refuse = true;
        var seller = await Supplier("Refused Farm");
        var message = await Tell(seller);
        var start = Clock.Now;
        await Mail().SendDueAsync();
        Assert.Equal((MessageState.Waiting, 1, start.AddMinutes(5)), ((await Now(message)).State, (await Now(message)).Tries, (await Now(message)).NextTryAt));
        Clock.Now = start.AddMinutes(4);
        await Mail().SendDueAsync(); // not due yet
        Assert.Equal(1, (await Now(message)).Tries);
        Clock.Now = start.AddMinutes(5);
        await Mail().SendDueAsync();
        Assert.Equal((MessageState.Waiting, 2, start.AddMinutes(35)), ((await Now(message)).State, (await Now(message)).Tries, (await Now(message)).NextTryAt));
        Clock.Now = start.AddMinutes(35);
        await Mail().SendDueAsync();
        message = await Now(message);
        Assert.Equal((MessageState.Failed, 3, null), (message.State, message.Tries, message.NextTryAt));
        Assert.NotNull(message.Error);
        Assert.Equal(3, _smtp.Connections);
        Assert.Empty(_smtp.Received);
        var cases = await Look(null, AdminViews.Cases);
        Assert.Single(cases, c => c.Kind == CaseKind.FailedEmail && c.Id == message.Id);
    }

    [Fact]
    public async Task With_the_demo_nothing_is_sent()
    {
        var seller = await Supplier("Demo Farm");
        var waiting = await Tell(seller); // before the demo
        await using (var db = Db())
            await db.Settings.ExecuteUpdateAsync(s => s.SetProperty(x => x.IsDemo, true));
        var message = await Tell(seller);
        Assert.Equal((MessageState.NotSent, null), (message.State, message.NextTryAt));
        await Mail().SendDueAsync();
        Assert.Equal((MessageState.Waiting, 0), ((await Now(waiting)).State, (await Now(waiting)).Tries));
        Assert.Equal(0, _smtp.Connections);
    }

    public override async Task DisposeAsync()
    {
        await base.DisposeAsync();
        _smtp.Dispose();
    }
}

/// <summary>Without the section Email nothing is sent: the copy is kept as "not sent".</summary>
public class EmailNotSetUpTests(TestDatabase database) : FlowTest(database)
{
    [Fact]
    public async Task Without_email_a_message_is_kept_as_not_sent()
    {
        var seller = await Supplier("Quiet Farm");
        await Run(Actor.Time, work => work.Supplier(seller.Id, NotificationKind.OrderToAccept, null, "Accept: Potatoes", "Potatoes: accept it.", "/supplier/orders/1"));
        await using var db = Db();
        var messages = await db.Messages.AsNoTracking().ToListAsync();
        Assert.NotEmpty(messages);
        Assert.All(messages, m => Assert.Equal((MessageState.NotSent, null), (m.State, m.NextTryAt)));
        var mail = new MailService(Services.GetRequiredService<IServiceScopeFactory>(), Writer, AppClock, Services.GetRequiredService<IOptions<EmailOptions>>(), NullLogger<MailService>.Instance);
        await mail.SendDueAsync();
        Assert.All(await db.Messages.AsNoTracking().ToListAsync(), m => Assert.Equal(0, m.Tries));
    }
}

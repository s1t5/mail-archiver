using System.Buffers;
using System.Net;
using System.Net.Sockets;
using MailArchiver.Data;
using MailArchiver.Models;
using MailArchiver.Services.Core;
using MailArchiver.Services.Shared;
using MailArchiver.Services.Smtp;
using MailArchiver.Utilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using SmtpServer;
using SmtpServer.Mail;
using SmtpServer.Storage;

namespace MailArchiver.Tests.Services.Smtp;

internal static class SmtpTestSupport
{
    public static ServiceProvider BuildServices(
        string connectionString,
        SmtpIngestOptions? smtpOptions = null,
        RawMessageOptions? rawOptions = null,
        bool failRawPersist = false)
    {
        var services = new ServiceCollection();
        services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.Warning));
        services.AddDbContext<MailArchiverDbContext>(options => options.UseNpgsql(connectionString));
        services.AddSingleton<IOptions<SmtpIngestOptions>>(
            Options.Create(smtpOptions ?? new SmtpIngestOptions()));
        services.AddSingleton<IOptions<RawMessageOptions>>(
            Options.Create(rawOptions ?? new RawMessageOptions()));
        services.AddSingleton<IOptions<BatchOperationOptions>>(
            Options.Create(new BatchOperationOptions()));
        services.AddSingleton<IOptions<TimeZoneOptions>>(
            Options.Create(new TimeZoneOptions { DisplayTimeZoneId = "Europe/Berlin" }));
        services.AddScoped<DateTimeHelper>();
        services.AddScoped<PostgresRawMessageStore>();
        services.AddScoped<IRawMessageStore>(sp => failRawPersist
            ? new FailingPersistStore(sp.GetRequiredService<PostgresRawMessageStore>())
            : sp.GetRequiredService<PostgresRawMessageStore>());
        services.AddScoped<EmailCoreService>();
        services.AddScoped<SmtpAccountProvisioner>();
        services.AddScoped<SmtpRecipientResolver>();
        services.AddSingleton<SmtpIngestStatus>();
        services.AddSingleton<SmtpMessageStore>();
        services.AddSingleton<SmtpRecipientFilter>();
        return services.BuildServiceProvider();
    }

    public static byte[] BuildMessageBytes(
        string from,
        IEnumerable<string> to,
        string subject,
        string body,
        string? messageId = null,
        DateTimeOffset? date = null)
    {
        var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(from));
        foreach (var recipient in to)
        {
            message.To.Add(MailboxAddress.Parse(recipient));
        }

        message.Subject = subject;
        message.Date = date ?? DateTimeOffset.UtcNow;
        if (!string.IsNullOrEmpty(messageId))
        {
            message.MessageId = messageId;
        }

        message.Body = new TextPart("plain") { Text = body };
        using var stream = new MemoryStream();
        message.WriteTo(stream);
        return stream.ToArray();
    }

    public static ReadOnlySequence<byte> Sequence(byte[] bytes) => new(bytes);

    public static TestTransaction Transaction(string from, params string[] recipients)
        => new()
        {
            From = Mailbox(from),
            To = recipients.Select(Mailbox).ToList()
        };

    public static IMailbox Mailbox(string address)
    {
        var at = address.LastIndexOf('@');
        return new TestMailbox
        {
            User = at > 0 ? address[..at] : address,
            Host = at > 0 ? address[(at + 1)..] : string.Empty
        };
    }

    public static int GetFreeTcpPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    /// <summary>
    /// Store whose CreateRow succeeds but whose write fails: the shape of a full disk after
    /// the email row has already been committed.
    /// </summary>
    private sealed class FailingPersistStore : IRawMessageStore
    {
        private readonly IRawMessageStore _inner;

        public FailingPersistStore(IRawMessageStore inner) => _inner = inner;

        public string StorageType => _inner.StorageType;

        public RawMessage? CreateRow(int emailId, RawMessageCapture? capture)
            => _inner.CreateRow(emailId, capture);

        public Task PersistAsync(RawMessage row, RawMessageCapture? capture)
            => throw new IOException("simulated write failure");

        public Task<bool> ExistsAsync(int emailId) => _inner.ExistsAsync(emailId);

        public Task<RawMessageContent?> ReadAsync(int emailId) => _inner.ReadAsync(emailId);

        public Task<string?> VerifyAsync(int emailId) => _inner.VerifyAsync(emailId);

        public Task<IReadOnlyList<RawMessageIntegrityFailure>> VerifyBatchAsync(
            IReadOnlyList<RawMessage> rows, CancellationToken cancellationToken = default)
            => _inner.VerifyBatchAsync(rows, cancellationToken);

        public Task DeleteAsync(IReadOnlyCollection<int> emailIds, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    public sealed class TestMailbox : IMailbox
    {
        public string User { get; set; } = string.Empty;
        public string Host { get; set; } = string.Empty;
    }

    public sealed class TestTransaction : IMessageTransaction
    {
        public IMailbox From { get; set; } = new TestMailbox();
        public IList<IMailbox> To { get; set; } = new List<IMailbox>();
        public IReadOnlyDictionary<string, string> Parameters { get; } =
            new Dictionary<string, string>();
    }
}

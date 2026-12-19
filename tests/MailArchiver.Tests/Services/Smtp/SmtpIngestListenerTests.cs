using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using MailArchiver.Data;
using MailArchiver.Models;
using MailArchiver.Services.Smtp;
using MailArchiver.Tests.Infrastructure;
using MailArchiver.Tests.Shared;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MimeKit;
using Xunit;

namespace MailArchiver.Tests.Services.Smtp;

[Collection(TestDbFixture.CollectionName)]
public class SmtpIngestListenerTests
{
    private readonly TestDbFixture _fixture;

    public SmtpIngestListenerTests(TestDbFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Listener_ReceivesMessageAndArchivesIt()
    {
        var marker = Guid.NewGuid().ToString("N");
        var domain = $"listener-{marker}.test.local";
        var recipient = $"alice@{domain}";
        var messageId = $"{marker}@smtp.test.local";
        var mappingIds = new List<int>();
        var accountIds = new List<int>();
        var port = SmtpTestSupport.GetFreeTcpPort();
        var options = new SmtpIngestOptions
        {
            Enabled = true,
            Endpoints = { new SmtpEndpointOptions { Address = "127.0.0.1", Port = port } }
        };
        using var provider = SmtpTestSupport.BuildServices(_fixture.ConnectionString, options);
        var service = CreateService(provider);
        try
        {
            await using (var db = _fixture.CreateContext())
            {
                var account = await SeedAccountAsync(db, recipient);
                accountIds.Add(account.Id);
                mappingIds.Add((await SeedMappingAsync(db, recipient, account.Id)).Id);
            }

            await service.StartAsync(CancellationToken.None);
            await WaitUntilAsync(() => provider.GetRequiredService<SmtpIngestStatus>().IsRunning);

            var message = BuildMessage($"sender@{domain}", recipient, "Listener test", messageId);
            await SendAsync(port, message, SecureSocketOptions.None, null);

            await using var verify = _fixture.CreateContext();
            var email = await verify.ArchivedEmails.SingleAsync(e => e.MessageId == messageId);
            Assert.Equal(accountIds[0], email.MailAccountId);
            Assert.Equal("INBOX", email.FolderName);
            Assert.Equal("Listener test", email.Subject);
            var delivery = await verify.SmtpDeliveries.SingleAsync(d => d.MessageId == messageId);
            Assert.Equal(SmtpDeliveryResult.Stored, delivery.Result);
        }
        finally
        {
            await StopAsync(service);
            await CleanupAsync(marker, mappingIds, accountIds);
        }
    }

    [Fact]
    public async Task Listener_WithCertificate_AcceptsStartTls()
    {
        var marker = Guid.NewGuid().ToString("N");
        var domain = $"tls-{marker}.test.local";
        var recipient = $"alice@{domain}";
        var messageId = $"{marker}@smtp.test.local";
        var mappingIds = new List<int>();
        var accountIds = new List<int>();
        var port = SmtpTestSupport.GetFreeTcpPort();
        var certificatePath = Path.Combine(Path.GetTempPath(), $"smtp-listener-{marker}.pfx");
        CreateCertificateFile(certificatePath, "test");
        var options = new SmtpIngestOptions
        {
            Enabled = true,
            Endpoints =
            {
                new SmtpEndpointOptions
                {
                    Address = "127.0.0.1",
                    Port = port,
                    CertificatePath = certificatePath,
                    CertificatePassword = "test"
                }
            }
        };
        using var provider = SmtpTestSupport.BuildServices(_fixture.ConnectionString, options);
        var service = CreateService(provider);
        try
        {
            await using (var db = _fixture.CreateContext())
            {
                var account = await SeedAccountAsync(db, recipient);
                accountIds.Add(account.Id);
                mappingIds.Add((await SeedMappingAsync(db, recipient, account.Id)).Id);
            }

            await service.StartAsync(CancellationToken.None);
            await WaitUntilAsync(() => provider.GetRequiredService<SmtpIngestStatus>().IsRunning);

            var message = BuildMessage($"sender@{domain}", recipient, "STARTTLS test", messageId);
            await SendAsync(port, message, SecureSocketOptions.StartTls, (_, _, _, _) => true);

            await using var verify = _fixture.CreateContext();
            Assert.True(await verify.ArchivedEmails.AnyAsync(e => e.MessageId == messageId));
        }
        finally
        {
            await StopAsync(service);
            if (File.Exists(certificatePath))
            {
                File.Delete(certificatePath);
            }
            await CleanupAsync(marker, mappingIds, accountIds);
        }
    }

    [Fact]
    public async Task Listener_StrictRecipientFilter_RejectsUnknownRecipient()
    {
        var marker = Guid.NewGuid().ToString("N");
        var domain = $"strict-{marker}.test.local";
        var known = $"known@{domain}";
        var unknown = $"unknown@{domain}";
        var messageId = $"{marker}@smtp.test.local";
        var mappingIds = new List<int>();
        var accountIds = new List<int>();
        var port = SmtpTestSupport.GetFreeTcpPort();
        var options = new SmtpIngestOptions
        {
            Enabled = true,
            AcceptUnknownRecipients = false,
            Endpoints = { new SmtpEndpointOptions { Address = "127.0.0.1", Port = port } }
        };
        using var provider = SmtpTestSupport.BuildServices(_fixture.ConnectionString, options);
        var service = CreateService(provider);
        try
        {
            await using (var db = _fixture.CreateContext())
            {
                var account = await SeedAccountAsync(db, known);
                accountIds.Add(account.Id);
                mappingIds.Add((await SeedMappingAsync(db, known, account.Id)).Id);
            }

            await service.StartAsync(CancellationToken.None);
            await WaitUntilAsync(() => provider.GetRequiredService<SmtpIngestStatus>().IsRunning);

            var message = BuildMessage($"sender@{domain}", unknown, "Rejected", messageId);
            await Assert.ThrowsAsync<SmtpCommandException>(
                () => SendAsync(port, message, SecureSocketOptions.None, null));

            await using var verify = _fixture.CreateContext();
            Assert.False(await verify.ArchivedEmails.AnyAsync(e => e.MessageId == messageId));
        }
        finally
        {
            await StopAsync(service);
            await CleanupAsync(marker, mappingIds, accountIds);
        }
    }

    private static SmtpIngestService CreateService(ServiceProvider provider)
        => new(
            provider.GetRequiredService<IOptions<SmtpIngestOptions>>(),
            provider.GetRequiredService<SmtpMessageStore>(),
            provider.GetRequiredService<SmtpRecipientFilter>(),
            provider.GetRequiredService<SmtpIngestStatus>(),
            NullLogger<SmtpIngestService>.Instance);

    private static MimeMessage BuildMessage(string from, string to, string subject, string messageId)
    {
        var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(from));
        message.To.Add(MailboxAddress.Parse(to));
        message.Subject = subject;
        message.MessageId = messageId;
        message.Body = new TextPart("plain") { Text = "Hello via SMTP" };
        return message;
    }

    private static async Task SendAsync(
        int port, MimeMessage message, SecureSocketOptions socketOptions,
        RemoteCertificateValidationCallback? validationCallback)
    {
        using var client = new SmtpClient();
        if (validationCallback != null)
        {
            client.ServerCertificateValidationCallback = validationCallback;
        }

        await client.ConnectAsync("127.0.0.1", port, socketOptions, CancellationToken.None);
        try
        {
            await client.SendAsync(FormatOptions.Default, message, CancellationToken.None, null);
        }
        finally
        {
            try
            {
                await client.DisconnectAsync(true, CancellationToken.None);
            }
            catch
            {
                // The connection may already be closed after a rejected recipient.
            }
        }
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException("SMTP listener did not start in time.");
            }
            await Task.Delay(25);
        }
    }

    private static async Task StopAsync(SmtpIngestService service)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try
        {
            await service.StopAsync(cts.Token);
        }
        catch (OperationCanceledException)
        {
            // The listener did not stop in time; the test still reports the real assertion.
        }
        finally
        {
            service.Dispose();
        }
    }

    private static void CreateCertificateFile(string path, string password)
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest(
            "CN=localhost", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var certificate = request.CreateSelfSigned(
            DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        File.WriteAllBytes(path, certificate.Export(X509ContentType.Pfx, password));
    }

    private static async Task<MailAccount> SeedAccountAsync(MailArchiverDbContext db, string address)
    {
        var account = new MailAccount
        {
            Name = address,
            EmailAddress = address,
            Provider = ProviderType.IMPORT,
            IsEnabled = true,
            LastSync = DateTime.UtcNow
        };
        db.MailAccounts.Add(account);
        await db.SaveChangesAsync();
        return account;
    }

    private static async Task<SmtpRecipientMapping> SeedMappingAsync(
        MailArchiverDbContext db, string pattern, int accountId)
    {
        var mapping = new SmtpRecipientMapping
        {
            Pattern = pattern,
            Kind = SmtpMappingKind.Account,
            MailAccountId = accountId,
            IsEnabled = true
        };
        db.SmtpRecipientMappings.Add(mapping);
        await db.SaveChangesAsync();
        return mapping;
    }

    private async Task CleanupAsync(string marker, List<int> mappingIds, List<int> accountIds)
    {
        await using var cleanup = _fixture.CreateContext();
        await cleanup.SmtpDeliveries
            .Where(d => d.EnvelopeTo.Contains(marker))
            .ExecuteDeleteAsync();
        if (mappingIds.Count > 0)
        {
            await cleanup.SmtpRecipientMappings
                .Where(m => mappingIds.Contains(m.Id))
                .ExecuteDeleteAsync();
        }
        await TestAccountCleanup.DeleteAccountsAsync(cleanup, accountIds.ToArray());
    }
}

using MailArchiver.Models;
using MailKit;
using MailKit.Net.Imap;
using MimeKit;

namespace MailArchiver.Services.Providers.Imap;

/// <summary>
/// Appends a freshly built draft message to an IMAP mailbox.
/// Unlike restore, the message is new, so the INTERNALDATE is the creation
/// time and the append carries the draft flag. The folder is never created.
/// </summary>
public class ImapDraftService
{
    private readonly ILogger<ImapDraftService> _logger;
    private readonly ImapConnectionFactory? _connectionFactory;
    private readonly Func<MailAccount, Task<IMailFolder?>>? _folderResolver;
    private readonly Func<IMailFolder, MimeMessage, DateTimeOffset, Task>? _append;

    public ImapDraftService(
        ILogger<ImapDraftService> logger,
        ImapConnectionFactory? connectionFactory = null,
        Func<MailAccount, Task<IMailFolder?>>? folderResolver = null,
        Func<IMailFolder, MimeMessage, DateTimeOffset, Task>? append = null)
    {
        _logger = logger;
        _connectionFactory = connectionFactory;
        _folderResolver = folderResolver;
        _append = append;
    }

    public async Task<bool> CreateDraftAsync(MailAccount account, string folderFullPath, MimeMessage message)
    {
        var internalDate = DateTimeOffset.UtcNow;
        try
        {
            if (_folderResolver != null)
            {
                var resolved = await _folderResolver(account);
                if (resolved == null)
                {
                    _logger.LogWarning("Draft folder {Folder} not found for account {Account}", folderFullPath, account.Name);
                    return false;
                }

                await _append!(resolved, message, internalDate);
                return true;
            }

            using var client = _connectionFactory!.CreateImapClient(account.Name);
            client.Timeout = 180000;
            client.ServerCertificateValidationCallback = _connectionFactory!.ServerCertificateValidationCallback;
            await _connectionFactory!.ConnectWithFallbackAsync(client, account.ImapServer, account.ImapPort ?? 993, account.UseSSL, account.Name);
            await _connectionFactory!.AuthenticateClientAsync(client, account);

            IMailFolder folder;
            try
            {
                folder = await client.GetFolderAsync(folderFullPath);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Draft folder {Folder} not found for account {Account}", folderFullPath, account.Name);
                return false;
            }

            await folder.AppendAsync(message, MessageFlags.Draft, internalDate);
            _logger.LogInformation("Draft appended to folder {Folder} for account {Account}", folder.FullName, account.Name);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating draft in folder {Folder} for account {Account}", folderFullPath, account.Name);
            return false;
        }
    }
}

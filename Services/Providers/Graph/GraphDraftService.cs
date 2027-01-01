using MailArchiver.Models;
using Microsoft.Graph;
using Microsoft.Graph.Models;
using MimeKit;

namespace MailArchiver.Services.Providers.Graph;

/// <summary>
/// Creates a draft in a Microsoft Graph mailbox. Uses the JSON Message POST
/// with IsDraft=true, not the MIME-upload restore path, so the draft flag is
/// set reliably. The drafts folder is resolved first; it is never created.
/// </summary>
public class GraphDraftService
{
    private readonly ILogger<GraphDraftService> _logger;
    private readonly GraphAuthClientFactory? _authFactory;
    private readonly IGraphFolderService? _folderService;
    private readonly Func<MailAccount, Task<MailFolder?>>? _folderResolver;
    private readonly Func<MailFolder, Message, Task<Message?>>? _post;

    public GraphDraftService(
        ILogger<GraphDraftService> logger,
        GraphAuthClientFactory? authFactory = null,
        IGraphFolderService? folderService = null,
        Func<MailAccount, Task<MailFolder?>>? folderResolver = null,
        Func<MailFolder, Message, Task<Message?>>? post = null)
    {
        _logger = logger;
        _authFactory = authFactory;
        _folderService = folderService;
        _folderResolver = folderResolver;
        _post = post;
    }

    public async Task<bool> CreateDraftAsync(MailAccount account, MimeMessage mime)
    {
        try
        {
            MailFolder? folder;
            if (_folderResolver != null)
            {
                folder = await _folderResolver(account);
            }
            else
            {
                var graphClient = _authFactory!.CreateGraphClient(account);
                var folders = await _folderService!.GetAllMailFoldersAsync(graphClient, account.EmailAddress);
                folder = await ResolveDraftsFolderAsync(graphClient, account.EmailAddress, folders);
            }

            if (folder == null)
            {
                _logger.LogWarning("No drafts folder found for account {Account}", account.Name);
                return false;
            }

            var message = ToGraphMessage(account, mime);
            Message? created;
            if (_post != null)
            {
                created = await _post(folder, message);
            }
            else
            {
                var graphClient = _authFactory!.CreateGraphClient(account);
                created = await graphClient.Users[account.EmailAddress].MailFolders[folder.Id].Messages.PostAsync(message);
            }

            if (created == null)
            {
                _logger.LogWarning("Graph returned no message when creating draft for account {Account}", account.Name);
                return false;
            }

            _logger.LogInformation("Draft created in folder {Folder} for account {Account}", folder.DisplayName, account.Name);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating draft for account {Account}", account.Name);
            return false;
        }
    }

    private async Task<MailFolder?> ResolveDraftsFolderAsync(
        GraphServiceClient graphClient, string upn, List<MailFolder> folders)
    {
        try
        {
            var wellKnown = await graphClient.Users[upn].MailFolders["draft"].GetAsync();
            if (wellKnown != null)
            {
                return wellKnown;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to resolve well-known draft folder for {Upn}", upn);
        }

        return folders.FirstOrDefault(f => _folderService!.IsDraftsFolder(f.DisplayName));
    }

    internal static Message ToGraphMessage(MailAccount account, MimeMessage mime)
    {
        var htmlBody = mime.HtmlBody;
        var textBody = mime.TextBody;
        return new Message
        {
            Subject = mime.Subject ?? string.Empty,
            Body = new ItemBody
            {
                ContentType = !string.IsNullOrEmpty(htmlBody) ? BodyType.Html : BodyType.Text,
                Content = !string.IsNullOrEmpty(htmlBody) ? htmlBody : (textBody ?? string.Empty)
            },
            Sender = new Recipient
            {
                EmailAddress = new EmailAddress { Address = account.EmailAddress, Name = account.EmailAddress }
            },
            ToRecipients = mime.To.OfType<MailboxAddress>()
                .Select(a => new Recipient { EmailAddress = new EmailAddress { Address = a.Address, Name = a.Name } })
                .ToList(),
            CcRecipients = mime.Cc.OfType<MailboxAddress>()
                .Select(a => new Recipient { EmailAddress = new EmailAddress { Address = a.Address, Name = a.Name } })
                .ToList(),
            IsDraft = true,
            IsRead = false
        };
    }
}

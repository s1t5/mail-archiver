using MailArchiver.Models;
using Microsoft.Graph;
using Microsoft.Graph.Models;
using MimeKit;

namespace MailArchiver.Services.Providers.Graph;

/// <summary>
/// Creates a draft in a Microsoft Graph mailbox. Uses the JSON Message POST
/// with IsDraft=true, not the MIME-upload restore path, so the draft flag is
/// set reliably. The agent's validated folder pick wins; the well-known
/// drafts folder and name matching are the fallback. It is never created.
/// </summary>
public class GraphDraftService
{
    private readonly ILogger<GraphDraftService> _logger;
    private readonly GraphAuthClientFactory? _authFactory;
    private readonly IGraphFolderService? _folderService;
    private readonly Func<MailAccount, string?, Task<MailFolder?>>? _folderResolver;
    private readonly Func<MailFolder, Message, Task<Message?>>? _post;

    public GraphDraftService(
        ILogger<GraphDraftService> logger,
        GraphAuthClientFactory? authFactory = null,
        IGraphFolderService? folderService = null,
        Func<MailAccount, string?, Task<MailFolder?>>? folderResolver = null,
        Func<MailFolder, Message, Task<Message?>>? post = null)
    {
        _logger = logger;
        _authFactory = authFactory;
        _folderService = folderService;
        _folderResolver = folderResolver;
        _post = post;
    }

    /// <summary>
    /// Creates the draft and returns the display name of the folder it landed
    /// in, or null when no folder could be used. The caller reports that name,
    /// so the result never claims a folder the draft did not reach.
    /// </summary>
    public async Task<string?> CreateDraftAsync(MailAccount account, MimeMessage mime, string? draftFolder = null)
    {
        try
        {
            MailFolder? folder;
            if (_folderResolver != null)
            {
                folder = await _folderResolver(account, draftFolder);
            }
            else
            {
                var graphClient = _authFactory!.CreateGraphClient(account);
                var folders = await _folderService!.GetAllMailFoldersAsync(graphClient, account.EmailAddress);
                folder = ResolveSelectedFolder(folders, draftFolder)
                    ?? await ResolveDraftsFolderAsync(graphClient, account.EmailAddress, folders);
            }

            if (folder == null)
            {
                _logger.LogWarning("No drafts folder found for account {Account}", account.Name);
                return null;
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
                return null;
            }

            _logger.LogInformation("Draft created in folder {Folder} for account {Account}", folder.DisplayName, account.Name);
            return folder.DisplayName;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating draft for account {Account}", account.Name);
            return null;
        }
    }

    /// <summary>
    /// Matches the agent's validated pick against the live folder list by
    /// display name, case-insensitive. Returns null when the pick is empty or
    /// no longer exists, so the caller can fall back to the well-known folder.
    /// </summary>
    internal static MailFolder? ResolveSelectedFolder(List<MailFolder> folders, string? draftFolder)
    {
        if (string.IsNullOrWhiteSpace(draftFolder))
        {
            return null;
        }

        return folders.FirstOrDefault(f =>
            string.Equals(f.DisplayName, draftFolder, StringComparison.OrdinalIgnoreCase));
    }

    private async Task<MailFolder?> ResolveDraftsFolderAsync(
        GraphServiceClient graphClient, string upn, List<MailFolder> folders)
    {
        try
        {
            var wellKnown = await graphClient.Users[upn].MailFolders["drafts"].GetAsync();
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

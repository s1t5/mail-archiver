using System.ComponentModel;
using MailArchiver.Data;
using MailArchiver.Models;
using MailArchiver.Models.Api;
using MailArchiver.Services;
using MailArchiver.Services.Providers.Graph;
using MailArchiver.Services.Providers.Imap;
using MailArchiver.Services.Shared;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MimeKit;
using ModelContextProtocol.Server;

namespace MailArchiver.Mcp.Tools;

/// <summary>
/// MCP write tool for creating drafts in a live mailbox. The agent picks the
/// drafts folder from list_folders, the server re-validates it and appends a
/// fresh message, never sending anything. Gated by Mcp:AllowDraftCreation.
/// </summary>
[McpServerToolType]
public class DraftsMcpTool : McpToolBase
{
    private readonly MailArchiverDbContext _context;
    private readonly McpOptions _options;
    private readonly IAccessLogService _accessLogService;
    private readonly ImapDraftService? _imapDraftService;
    private readonly GraphDraftService? _graphDraftService;
    private readonly ImapConnectionFactory? _imapConnectionFactory;
    private readonly IImapFolderService? _imapFolderService;
    private readonly GraphAuthClientFactory? _graphAuthFactory;
    private readonly IGraphFolderService? _graphFolderService;
    private readonly Func<MailAccount, Task<List<DraftFolderResolver.DraftFolderInput>>>? _folderLister;
    private readonly Func<MailAccount, MimeMessage, string, Task<bool>>? _imapCreator;
    private readonly Func<MailAccount, MimeMessage, string?, Task<string?>>? _graphCreator;

    public DraftsMcpTool(
        MailArchiverDbContext context,
        IOptions<McpOptions> options,
        IAccessLogService accessLogService,
        IHttpContextAccessor httpContextAccessor,
        ImapDraftService? imapDraftService = null,
        GraphDraftService? graphDraftService = null,
        ImapConnectionFactory? imapConnectionFactory = null,
        IImapFolderService? imapFolderService = null,
        GraphAuthClientFactory? graphAuthFactory = null,
        IGraphFolderService? graphFolderService = null,
        Func<MailAccount, Task<List<DraftFolderResolver.DraftFolderInput>>>? folderLister = null,
        Func<MailAccount, MimeMessage, string, Task<bool>>? imapCreator = null,
        Func<MailAccount, MimeMessage, string?, Task<string?>>? graphCreator = null)
        : base(httpContextAccessor)
    {
        _context = context;
        _options = options.Value;
        _accessLogService = accessLogService;
        _imapDraftService = imapDraftService;
        _graphDraftService = graphDraftService;
        _imapConnectionFactory = imapConnectionFactory;
        _imapFolderService = imapFolderService;
        _graphAuthFactory = graphAuthFactory;
        _graphFolderService = graphFolderService;
        _folderLister = folderLister;
        _imapCreator = imapCreator;
        _graphCreator = graphCreator;
    }

    [McpServerTool(Name = "create_draft")]
    [Description("Creates a draft message in the drafts folder of a mail account. This tool NEVER sends mail; it only stores a draft for human review. Workflow: 1) call list_accounts to find the account, 2) call list_folders for that account and pick the folder marked as drafts (well-known draft folder, special-use \\Drafts, or a name like Drafts/Entwürfe, never INBOX or a sent folder), 3) call get_email for the original mail when replying, 4) call this tool. If no drafts folder exists, return the candidate list to the user instead of guessing.")]
    public async Task<DraftResultDto> CreateDraftAsync(
        [Description("The mail account id from list_accounts.")] int accountId,
        [Description("Full path of the drafts folder as returned by list_folders.")] string draftFolder,
        [Description("Recipient addresses, comma-separated.")] string to,
        [Description("Optional CC recipient addresses, comma-separated.")] string? cc = null,
        [Description("Subject. Optional when originalEmailId is given, then Re: <original subject> is used.")] string? subject = null,
        [Description("Draft body. Required.")] string? body = null,
        [Description("True when body is HTML, false for plain text. Default false.")] bool bodyIsHtml = false,
        [Description("Optional archived email id from get_email to reply to, for threading headers.")] int? originalEmailId = null)
    {
        var result = new DraftResultDto { AccountId = accountId, DraftFolder = draftFolder };

        if (!_options.AllowDraftCreation)
        {
            result.Error = "Draft creation is disabled (Mcp:AllowDraftCreation=false).";
            return result;
        }

        if (string.IsNullOrWhiteSpace(to) || string.IsNullOrWhiteSpace(body))
        {
            result.Error = "Both to and body are required.";
            return result;
        }

        if ((body?.Length ?? 0) > _options.MaxDraftBytes)
        {
            result.Error = $"Draft body exceeds the configured limit of {_options.MaxDraftBytes} bytes.";
            return result;
        }

        var allowed = await GetAllowedAccountIdsAsync();
        if (allowed != null && !allowed.Contains(accountId))
        {
            result.Error = $"Account {accountId} is not accessible.";
            return result;
        }

        var account = await _context.MailAccounts.FindAsync(accountId);
        if (account == null || !account.IsEnabled)
        {
            result.Error = $"Account {accountId} was not found or is disabled.";
            return result;
        }

        ArchivedEmail? original = null;
        if (originalEmailId.HasValue)
        {
            original = await _context.ArchivedEmails
                .FirstOrDefaultAsync(e => e.Id == originalEmailId.Value && e.MailAccountId == accountId);
            if (original == null)
            {
                result.Error = $"Original email {originalEmailId.Value} was not found for account {accountId}.";
                return result;
            }
        }

        var candidates = await ListDraftFolderInputsAsync(account);
        var ranked = DraftFolderResolver.Rank(candidates);
        result.Candidates = ranked.Select(c => c.FullPath).ToList();
        if (ranked.Count == 0)
        {
            result.Error = "No drafts folder found for this account. Ask the user to create one, then retry.";
            return result;
        }

        if (!ranked.Any(c => string.Equals(c.FullPath, draftFolder, StringComparison.OrdinalIgnoreCase)))
        {
            result.Error = $"Folder '{draftFolder}' is not a drafts folder. Candidates: {string.Join(", ", result.Candidates)}. Pick one of these and retry.";
            return result;
        }

        var mime = DraftMessageBuilder.Build(
            account.EmailAddress,
            to,
            cc,
            subject,
            bodyIsHtml ? null : body,
            bodyIsHtml ? body : null,
            original);

        bool created;
        if (account.Provider == ProviderType.IMAP || account.Provider == ProviderType.MSA)
        {
            result.Provider = "IMAP";
            created = _imapCreator != null
                ? await _imapCreator(account, mime, draftFolder)
                : _imapDraftService != null
                    ? await _imapDraftService.CreateDraftAsync(account, draftFolder, mime)
                    : false;
        }
        else if (account.Provider == ProviderType.M365)
        {
            result.Provider = "Graph";
            string? createdFolder;
            if (_graphCreator != null)
            {
                createdFolder = await _graphCreator(account, mime, draftFolder);
            }
            else if (_graphDraftService != null)
            {
                createdFolder = await _graphDraftService.CreateDraftAsync(account, mime, draftFolder);
            }
            else
            {
                createdFolder = null;
            }

            if (createdFolder != null)
            {
                // Report the folder the draft actually landed in, not the pick.
                result.DraftFolder = createdFolder;
                created = true;
            }
            else
            {
                created = false;
            }
        }
        else
        {
            result.Error = $"Provider {account.Provider} does not support drafts.";
            return result;
        }

        if (!created)
        {
            result.Error = "The draft could not be stored in the drafts folder.";
            return result;
        }

        result.Success = true;
        result.MessageId = mime.MessageId;
        await _accessLogService.LogAccessAsync(
            CurrentUsername,
            AccessLogType.DraftCreated,
            emailSubject: Truncate(subject ?? original?.Subject, 255));
        return result;
    }

    private async Task<List<DraftFolderResolver.DraftFolderInput>> ListDraftFolderInputsAsync(MailAccount account)
    {
        if (_folderLister != null)
        {
            return await _folderLister(account);
        }

        if (account.Provider == ProviderType.IMAP || account.Provider == ProviderType.MSA)
        {
            if (_imapConnectionFactory == null || _imapFolderService == null)
            {
                return new List<DraftFolderResolver.DraftFolderInput>();
            }

            using var client = _imapConnectionFactory.CreateImapClient(account.Name);
            client.Timeout = 180000;
            client.ServerCertificateValidationCallback = _imapConnectionFactory.ServerCertificateValidationCallback;
            await _imapConnectionFactory.ConnectWithFallbackAsync(client, account.ImapServer, account.ImapPort ?? 993, account.UseSSL, account.Name);
            await _imapConnectionFactory.AuthenticateClientAsync(client, account);
            var folders = await _imapFolderService.GetAllFoldersAsync(client, account.Name);
            return folders.Select(f => new DraftFolderResolver.DraftFolderInput
            {
                Name = f.Name,
                FullPath = f.FullName,
                HasDraftSpecialUse = f.Attributes.HasFlag(MailKit.FolderAttributes.Drafts)
            }).ToList();
        }

        if (_graphAuthFactory == null || _graphFolderService == null)
        {
            return new List<DraftFolderResolver.DraftFolderInput>();
        }

        var graphClient = _graphAuthFactory.CreateGraphClient(account);
        var graphFolders = await _graphFolderService.GetAllMailFoldersAsync(graphClient, account.EmailAddress);
        return graphFolders.Select(f => new DraftFolderResolver.DraftFolderInput
        {
            Name = f.DisplayName ?? string.Empty,
            FullPath = f.DisplayName ?? string.Empty,
            IsWellKnownDrafts = string.Equals(f.DisplayName, "Drafts", StringComparison.OrdinalIgnoreCase)
        }).ToList();
    }

    private static string? Truncate(string? value, int maxLength)
        => string.IsNullOrEmpty(value) || value.Length <= maxLength ? value : value[..maxLength];
}

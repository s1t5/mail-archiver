using System.Net;
using System.Security.Cryptography.X509Certificates;
using MailArchiver.Models;
using Microsoft.Extensions.Options;
using SmtpServer;
using SmtpServer.ComponentModel;
using SmtpServer.Protocol;

namespace MailArchiver.Services.Smtp
{
    /// <summary>
    /// Runs the optional SMTP listener. Disabled by default; a bind failure is logged and
    /// retried after 30 seconds so a temporarily occupied port does not stop the application.
    /// </summary>
    public sealed class SmtpIngestService : BackgroundService
    {
        private readonly SmtpIngestOptions _options;
        private readonly SmtpMessageStore _messageStore;
        private readonly SmtpRecipientFilter _recipientFilter;
        private readonly SmtpIngestStatus _status;
        private readonly ILogger<SmtpIngestService> _logger;

        public SmtpIngestService(
            IOptions<SmtpIngestOptions> options,
            SmtpMessageStore messageStore,
            SmtpRecipientFilter recipientFilter,
            SmtpIngestStatus status,
            ILogger<SmtpIngestService> logger)
        {
            _options = options.Value;
            _messageStore = messageStore;
            _recipientFilter = recipientFilter;
            _status = status;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!_options.Enabled)
            {
                _logger.LogInformation("SMTP ingest is disabled.");
                return;
            }

            if (_options.Endpoints.Count == 0)
            {
                _logger.LogWarning("SMTP ingest is enabled but no endpoints are configured.");
                return;
            }

            if (_options.RequireAuthentication && string.IsNullOrWhiteSpace(_options.Username))
            {
                _logger.LogWarning(
                    "SMTP ingest: RequireAuthentication is enabled but no Username is configured; every AUTH attempt will be rejected.");
            }

            var endpointLabels = _options.Endpoints
                .Select(e => $"{e.Address}:{e.Port}")
                .ToList();

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    var server = BuildServer();
                    _status.MarkStarted(endpointLabels);
                    _logger.LogInformation("SMTP ingest listening on {Endpoints}", string.Join(", ", endpointLabels));

                    await server.StartAsync(stoppingToken);
                    _status.MarkStopped();
                    return;
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _status.MarkStopped();
                    _status.MarkError(ex);
                    _logger.LogError(ex, "SMTP ingest listener failed; retrying in 30 seconds");
                    try
                    {
                        await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                }
            }

            _status.MarkStopped();
        }

        private global::SmtpServer.SmtpServer BuildServer()
        {
            var builder = new SmtpServerOptionsBuilder()
                .ServerName("mail-archiver")
                .MaxMessageSize((int)Math.Min((long)_options.MaxMessageSizeMb * 1024 * 1024, int.MaxValue), MaxMessageSizeHandling.Strict);

            foreach (var endpoint in _options.Endpoints)
            {
                var configured = endpoint;
                builder.Endpoint(b =>
                {
                    b.Endpoint(new IPEndPoint(IPAddress.Parse(configured.Address), configured.Port));
                    b.IsSecure(configured.ImplicitTls);
                    if (!string.IsNullOrWhiteSpace(configured.CertificatePath))
                    {
                        var certificate = X509CertificateLoader.LoadPkcs12FromFile(
                            configured.CertificatePath, configured.CertificatePassword);
                        b.Certificate(certificate);
                    }

                    if (_options.RequireAuthentication)
                    {
                        b.AuthenticationRequired(true);
                    }
                });
            }

            var provider = new SmtpServer.ComponentModel.ServiceProvider();
            provider.Add(_messageStore);
            provider.Add(_recipientFilter);
            if (_options.RequireAuthentication)
            {
                provider.Add(new SingleUserAuthenticator(_options.Username, _options.Password));
            }

            return new global::SmtpServer.SmtpServer(builder.Build(), provider);
        }
    }
}

using SmtpServer;
using SmtpServer.Authentication;

namespace MailArchiver.Services.Smtp
{
    /// <summary>Single credential configured for the upstream MTA.</summary>
    internal sealed class SingleUserAuthenticator : IUserAuthenticator
    {
        private readonly string _username;
        private readonly string _password;

        public SingleUserAuthenticator(string? username, string? password)
        {
            _username = username ?? string.Empty;
            _password = password ?? string.Empty;
        }

        public Task<bool> AuthenticateAsync(
            ISessionContext context, string user, string password, CancellationToken cancellationToken)
            => Task.FromResult(_username.Length > 0
                && string.Equals(user, _username, StringComparison.Ordinal)
                && string.Equals(password, _password, StringComparison.Ordinal));
    }
}

using MailArchiver.Models;

namespace MailArchiver.Services.Smtp
{
    /// <summary>In-memory listener status and counters shown on the SMTP ingest admin page.</summary>
    public sealed class SmtpIngestStatus
    {
        private readonly object _stateLock = new();
        private long _accepted;
        private long _stored;
        private long _duplicate;
        private long _unmapped;
        private long _failed;
        private DateTime? _lastReceivedAt;
        private string? _lastError;
        private DateTime? _lastErrorAt;
        private volatile bool _running;
        private IReadOnlyList<string> _endpoints = Array.Empty<string>();

        public bool IsRunning => _running;
        public IReadOnlyList<string> Endpoints => _endpoints;
        public long Accepted => Interlocked.Read(ref _accepted);
        public long Stored => Interlocked.Read(ref _stored);
        public long Duplicate => Interlocked.Read(ref _duplicate);
        public long Unmapped => Interlocked.Read(ref _unmapped);
        public long Failed => Interlocked.Read(ref _failed);

        public DateTime? LastReceivedAt
        {
            get { lock (_stateLock) { return _lastReceivedAt; } }
        }

        public string? LastError
        {
            get { lock (_stateLock) { return _lastError; } }
        }

        public DateTime? LastErrorAt
        {
            get { lock (_stateLock) { return _lastErrorAt; } }
        }

        public void MarkStarted(IEnumerable<string> endpoints)
        {
            _endpoints = endpoints.ToList();
            _running = true;
        }

        public void MarkStopped()
        {
            _running = false;
        }

        public void MarkError(Exception exception)
        {
            lock (_stateLock)
            {
                _lastError = exception.Message;
                _lastErrorAt = DateTime.UtcNow;
            }
        }

        public void Record(SmtpDeliveryResult result)
        {
            Interlocked.Increment(ref _accepted);
            switch (result)
            {
                case SmtpDeliveryResult.Stored:
                    Interlocked.Increment(ref _stored);
                    break;
                case SmtpDeliveryResult.Duplicate:
                    Interlocked.Increment(ref _duplicate);
                    break;
                case SmtpDeliveryResult.Unmapped:
                    Interlocked.Increment(ref _unmapped);
                    break;
                case SmtpDeliveryResult.Failed:
                    Interlocked.Increment(ref _failed);
                    break;
            }

            lock (_stateLock)
            {
                _lastReceivedAt = DateTime.UtcNow;
            }
        }
    }
}

namespace MailArchiver.Services.Shared
{
    /// <summary>
    /// The optional global daily sync window (MailSync:SyncWindowStart / MailSync:SyncWindowEnd).
    ///
    /// Scheduled syncs only run inside the window; outside it the scheduler tick dispatches
    /// nothing, silently. The window is inclusive of both endpoints and may wrap midnight
    /// (Start 22:00, End 06:00). "Current time" is evaluated in the timezone configured via
    /// TimeZone:DisplayTimeZoneId, falling back to UTC when the id is not a known timezone.
    ///
    /// Both settings null means the feature is off and behaviour is unchanged; only one set (or
    /// an unparseable value) is an invalid configuration and resolves to "off" as well, with a
    /// warning logged by the caller at startup.
    ///
    /// Pure (no I/O, no static state) so it can be unit-tested in isolation.
    /// </summary>
    public static class SyncWindow
    {
        private const string ClockFormat = "hh\\:mm";

        /// <summary>
        /// Resolves the two raw config values into a window.
        /// Returns true when the configuration is valid: either both values are empty (feature
        /// off, <paramref name="window"/> is null) or both parse as "HH:mm". Returns false for
        /// an invalid configuration - only one value set, or a value that is not "HH:mm" - in
        /// which case the caller should log a warning and treat the window as off.
        /// </summary>
        public static bool TryResolveWindow(
            string? start,
            string? end,
            out (TimeSpan Start, TimeSpan End)? window)
        {
            window = null;

            if (string.IsNullOrWhiteSpace(start) && string.IsNullOrWhiteSpace(end))
                return true; // feature off

            if (string.IsNullOrWhiteSpace(start) || string.IsNullOrWhiteSpace(end))
                return false; // only one side set

            if (!TryParseClock(start, out var startTime) || !TryParseClock(end, out var endTime))
                return false; // not "HH:mm"

            window = (startTime, endTime);
            return true;
        }

        /// <summary>
        /// Whether the given UTC moment falls inside the window, in the given timezone.
        /// Both endpoints are inclusive; a window whose start is later than its end wraps
        /// midnight (22:00-06:00 covers 22:00-23:59 and 00:00-06:00).
        /// </summary>
        public static bool IsWithinWindow(
            DateTime utcNow,
            string? timeZoneId,
            TimeSpan start,
            TimeSpan end)
        {
            var timeZone = ResolveTimeZone(timeZoneId);
            var local = TimeZoneInfo.ConvertTimeFromUtc(
                utcNow.Kind == DateTimeKind.Utc ? utcNow : DateTime.SpecifyKind(utcNow, DateTimeKind.Utc),
                timeZone);
            var timeOfDay = local.TimeOfDay;

            return start <= end
                ? timeOfDay >= start && timeOfDay <= end
                : timeOfDay >= start || timeOfDay <= end; // wraps midnight
        }

        /// <summary>
        /// The configured display timezone, or UTC when the id is null/empty or not a known
        /// timezone id. The fallback keeps a typo in the configuration from taking the whole
        /// scheduler down - the window then simply applies in UTC.
        /// </summary>
        public static TimeZoneInfo ResolveTimeZone(string? timeZoneId)
        {
            if (!string.IsNullOrWhiteSpace(timeZoneId))
            {
                try
                {
                    return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
                }
                catch (TimeZoneNotFoundException)
                {
                    // fall through to UTC
                }
                catch (InvalidTimeZoneException)
                {
                    // fall through to UTC
                }
            }

            return TimeZoneInfo.Utc;
        }

        private static bool TryParseClock(string value, out TimeSpan timeOfDay)
        {
            return TimeSpan.TryParseExact(value.Trim(), ClockFormat, null, out timeOfDay)
                && timeOfDay >= TimeSpan.Zero
                && timeOfDay < TimeSpan.FromDays(1);
        }
    }
}

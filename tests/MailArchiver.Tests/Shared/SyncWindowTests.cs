using MailArchiver.Services.Shared;

namespace MailArchiver.Tests.Shared;

/// <summary>
/// The global sync window restricts scheduled syncs to a daily time range and may wrap
/// midnight. Both endpoints are inclusive, the window is evaluated in the configured display
/// timezone, and an invalid configuration (only one side set, or not "HH:mm") resolves to
/// "off" so the caller can warn and carry on. These rules are easy to get subtly wrong -
/// off-by-one at an endpoint, or the wrap case inverting - hence the tests.
/// </summary>
public class SyncWindowTests
{
    // A summer date so Europe/Berlin is deterministically UTC+2 (CEST).
    private static readonly DateTime UtcNow = new(2026, 7, 1, 22, 30, 0, DateTimeKind.Utc);

    private static bool IsWithin(string? timeZoneId, string start, string end, DateTime utcNow)
    {
        Assert.True(SyncWindow.TryResolveWindow(start, end, out var window));
        Assert.NotNull(window);
        return SyncWindow.IsWithinWindow(utcNow, timeZoneId, window!.Value.Start, window.Value.End);
    }

    // ---- configuration resolution ------------------------------------------------------------

    [Fact]
    public void Both_values_unset_disables_the_window()
    {
        Assert.True(SyncWindow.TryResolveWindow(null, null, out var window));
        Assert.Null(window);
    }

    [Fact]
    public void Only_a_start_is_an_invalid_configuration()
    {
        Assert.False(SyncWindow.TryResolveWindow("18:00", null, out _));
    }

    [Fact]
    public void Only_an_end_is_an_invalid_configuration()
    {
        Assert.False(SyncWindow.TryResolveWindow(null, "23:00", out _));
    }

    [Theory]
    [InlineData("25:00", "23:00")] // hour out of range
    [InlineData("18:00", "12:60")] // minute out of range
    [InlineData("abc", "23:00")]   // not a time at all
    [InlineData("7:00", "23:00")]  // not zero-padded HH:mm
    public void An_unparseable_value_is_an_invalid_configuration(string start, string end)
    {
        Assert.False(SyncWindow.TryResolveWindow(start, end, out _));
    }

    [Fact]
    public void A_valid_pair_resolves_to_the_window()
    {
        Assert.True(SyncWindow.TryResolveWindow("18:00", "23:00", out var window));
        Assert.Equal((TimeSpan.FromHours(18), TimeSpan.FromHours(23)), window);
    }

    // ---- inside / outside ---------------------------------------------------------------------

    [Fact]
    public void Inside_the_window_is_within()
    {
        Assert.True(IsWithin("Etc/UCT", "18:00", "23:00", UtcNow.AddHours(-2))); // 20:30 UTC
    }

    [Fact]
    public void Outside_the_window_is_not_within()
    {
        Assert.False(IsWithin("Etc/UCT", "18:00", "23:00", UtcNow.AddHours(-10))); // 12:30 UTC
    }

    [Theory]
    [InlineData("18:00", true)]
    [InlineData("23:00", true)]
    [InlineData("17:59", false)]
    [InlineData("23:01", false)]
    public void Both_endpoints_are_inclusive(string localTime, bool expected)
    {
        var at = new DateTime(2026, 7, 1, 0, 0, 0, DateTimeKind.Utc).Add(TimeSpan.Parse(localTime));

        Assert.Equal(expected, IsWithin("Etc/UCT", "18:00", "23:00", at));
    }

    // ---- wrap around midnight ------------------------------------------------------------------

    [Theory]
    [InlineData("22:00", true)]
    [InlineData("23:59", true)]
    [InlineData("00:00", true)]
    [InlineData("06:00", true)]  // inclusive end
    [InlineData("06:01", false)]
    [InlineData("12:00", false)]
    [InlineData("21:59", false)]
    public void A_window_wrapping_midnight_covers_both_sides(string localTime, bool expected)
    {
        var at = new DateTime(2026, 7, 1, 0, 0, 0, DateTimeKind.Utc).Add(TimeSpan.Parse(localTime));
        Assert.Equal(expected, IsWithin("Etc/UCT", "22:00", "06:00", at));
    }

    // ---- timezone handling ---------------------------------------------------------------------

    [Fact]
    public void The_window_is_evaluated_in_the_configured_timezone()
    {
        // 22:30 UTC is 00:30 in Europe/Berlin (CEST, UTC+2 in July): inside a 00:00-01:00
        // window there, outside it in UTC.
        Assert.True(IsWithin("Europe/Berlin", "00:00", "01:00", UtcNow));
        Assert.False(IsWithin("Etc/UCT", "00:00", "01:00", UtcNow));
    }

    [Fact]
    public void An_unknown_timezone_id_falls_back_to_utc()
    {
        Assert.True(IsWithin("Not/AZone", "22:00", "23:00", UtcNow)); // 22:30 UTC
        Assert.False(IsWithin("Not/AZone", "22:00", "23:00", UtcNow.AddHours(-10))); // 12:30 UTC
    }
}

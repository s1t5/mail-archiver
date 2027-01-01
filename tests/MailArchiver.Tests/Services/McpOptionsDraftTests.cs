using MailArchiver.Models;
using Xunit;

namespace MailArchiver.Tests.Services;

public class McpOptionsDraftTests
{
    [Fact]
    public void DraftCreationDefaultsToOff()
    {
        var options = new McpOptions();
        Assert.False(options.AllowDraftCreation);
    }

    [Fact]
    public void MaxDraftBytesDefaultsToTenMegabytes()
    {
        var options = new McpOptions();
        Assert.Equal(10_000_000L, options.MaxDraftBytes);
    }
}

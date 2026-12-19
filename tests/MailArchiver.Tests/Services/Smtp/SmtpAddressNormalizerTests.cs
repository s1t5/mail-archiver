using MailArchiver.Services.Smtp;
using Xunit;

namespace MailArchiver.Tests.Services.Smtp;

public class SmtpAddressNormalizerTests
{
    [Theory]
    [InlineData("Alice@Example.ORG", "alice@example.org")]
    [InlineData("  alice@example.org  ", "alice@example.org")]
    [InlineData("Alice Smith <Alice@Example.org>", "alice@example.org")]
    [InlineData("<alice@example.org>", "alice@example.org")]
    public void Normalize_ReturnsLowercaseAddress(string input, string expected)
    {
        Assert.Equal(expected, SmtpAddressNormalizer.Normalize(input));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Normalize_ReturnsNullForEmptyInput(string? input)
    {
        Assert.Null(SmtpAddressNormalizer.Normalize(input));
    }

    [Theory]
    [InlineData("alice@example.org", "alice@example.org")]
    [InlineData("  Alice@Example.org ", "alice@example.org")]
    [InlineData("@Example.ORG", "@example.org")]
    [InlineData("  @Example.org  ", "@example.org")]
    public void NormalizePattern_ReturnsLowercasePattern(string input, string expected)
    {
        Assert.Equal(expected, SmtpAddressNormalizer.NormalizePattern(input));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-an-address")]
    [InlineData("@")]
    [InlineData("@example.org@example.org")]
    [InlineData("alice@")]
    public void NormalizePattern_ReturnsNullForInvalidPattern(string? input)
    {
        Assert.Null(SmtpAddressNormalizer.NormalizePattern(input));
    }
}

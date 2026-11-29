using MailArchiver.Controllers;
using Xunit;

namespace MailArchiver.Tests.Controllers;

/// <summary>
/// The sanitizer that renders archived HTML bodies must not drop the text inside tags that HTML
/// does not define, and must still strip everything dangerous inside them.
/// </summary>
public class EmailsControllerHtmlSanitizerTests
{
    private static string Sanitize(string html) => EmailsController.BuildSanitizer().Sanitize(html);

    [Fact]
    public void WordSmartTagTypeInHead_KeepsTheBody()
    {
        // Outlook 2003 with Word as the editor: the self-closing tag does not close in HTML, so
        // the parser nests the whole body inside it.
        var html = "<html><head><meta name=Generator content=\"Microsoft Word 11\">"
            + "<o:SmartTagType namespaceuri=\"urn:schemas-microsoft-com:office:smarttags\" name=\"PersonName\"/>"
            + "</head><body><div class=Section1><p class=MsoNormal>Hi Bernie! How are you?</p></div></body></html>";

        var result = Sanitize(html);

        Assert.Contains("Hi Bernie! How are you?", result);
        Assert.DoesNotContain("smarttagtype", result, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void InlineUnknownTag_KeepsItsText()
    {
        var result = Sanitize("<p>Call <st1:PersonName w:st=\"on\">Anna</st1:PersonName> today</p>");

        Assert.Contains("Call Anna today", result);
    }

    [Fact]
    public void UnknownTag_DangerousChildrenAreStillRemoved()
    {
        var html = "<custom><script>alert(1)</script>"
            + "<a href=\"javascript:alert(2)\" onclick=\"steal()\">link</a><p>kept</p></custom>";

        var result = Sanitize(html);

        Assert.Contains("kept", result);
        Assert.Contains("link", result);
        Assert.DoesNotContain("<script", result, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("alert(", result);
        Assert.DoesNotContain("javascript:", result, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("onclick", result, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void KnownDisallowedTag_IsStillRemovedWithItsContent()
    {
        var result = Sanitize("<p>before</p><form action=\"https://example.com\"><p>inside form</p></form>");

        Assert.Contains("before", result);
        Assert.DoesNotContain("inside form", result);
    }
}

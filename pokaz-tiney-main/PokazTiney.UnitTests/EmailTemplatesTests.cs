using PokazTiney.Api.Services;

namespace PokazTiney.UnitTests;

public class EmailTemplatesTests
{
    [Theory]
    [InlineData("PasswordReset")]
    [InlineData("Invitation")]
    public void LinkTemplates_EncodeUntrustedLink(string template)
    {
        var link = "https://example.test/reset?x=\"<script>";
        var result = template == "PasswordReset"
            ? EmailTemplates.PasswordReset(link)
            : EmailTemplates.Invitation(link);

        Assert.Contains("&quot;", result.Html);
        Assert.Contains("&lt;script&gt;", result.Html);
        Assert.DoesNotContain("<script>", result.Html);
    }

    [Fact]
    public void TicketOrder_EncodesDynamicFieldsAndFormatsDate()
    {
        var result = EmailTemplates.TicketOrder("ORD<&", "Film <script>", ["A1", "B&2"], new DateTime(2026, 12, 12, 18, 30, 0));

        Assert.Contains("ORD&lt;&amp;", result.Subject);
        Assert.Contains("Film &lt;script&gt;", result.Html);
        Assert.Contains("A1, B&amp;2", result.Html);
        Assert.Contains("12.12.2026 18:30", result.Html);
        Assert.DoesNotContain("<script>", result.Html);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void RequestDecision_OmitsBlankReason(string? reason)
    {
        var result = EmailTemplates.RequestDecision("A User", 7, true, reason);

        Assert.DoesNotContain("<p><b>", result.Html);
        Assert.False(string.IsNullOrWhiteSpace(result.Subject));
    }

    [Fact]
    public void RequestDecision_EncodesNameAndReason()
    {
        var result = EmailTemplates.RequestDecision("<Admin>", 12, false, "A & B");

        Assert.Contains("&lt;Admin&gt;", result.Html);
        Assert.Contains("A &amp; B", result.Html);
        Assert.DoesNotContain("<Admin>", result.Html);
    }
}

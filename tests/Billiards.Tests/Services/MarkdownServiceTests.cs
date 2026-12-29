using Billiards.Web.Services;

namespace Billiards.Tests.Services;

public sealed class MarkdownServiceTests
{
    private readonly MarkdownService _service = new();

    [Fact]
    public void ToSafeHtml_RendersNormalMarkdown()
    {
        var html = _service.ToSafeHtml("## Luật thi đấu\n\n**Chạm 7**");

        Assert.Contains("<h2>Luật thi đấu</h2>", html);
        Assert.Contains("<strong>Chạm 7</strong>", html);
    }

    [Theory]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("<img src=x onerror=alert(1)>")]
    public void ToSafeHtml_DoesNotRenderRawHtml(string markdown)
    {
        var html = _service.ToSafeHtml(markdown);

        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<img", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ToSafeHtml_RemovesUnsafeLinkScheme()
    {
        var html = _service.ToSafeHtml("[click](javascript:alert('x'))");

        Assert.DoesNotContain("javascript:", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ToSafeHtml_UnwrapsPastedIndentedRuleLines()
    {
        var html = _service.ToSafeHtml("I. ĐỐI TƯỢNG\n    Đối tượng tham gia thi đấu\n    Đăng ký thi đấu");

        Assert.DoesNotContain("<pre>", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Đối tượng tham gia thi đấu", html);
        Assert.Contains("Đăng ký thi đấu", html);
    }

    [Fact]
    public void ToSafeHtml_CollapsesLooseListMarkersFromPastedRules()
    {
        var html = _service.ToSafeHtml("1.        Đối tượng tham gia thi đấu\n-        Vận động viên");

        Assert.DoesNotContain("<pre>", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Đối tượng tham gia thi đấu", html);
        Assert.Contains("Vận động viên", html);
    }

    [Fact]
    public void ToSafeHtml_KeepsFencedCodeBlocks()
    {
        var html = _service.ToSafeHtml("```\n    giữ nguyên\n```");

        Assert.Contains("<pre>", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("giữ nguyên", html);
    }
}

using System.Net;
using System.Text.RegularExpressions;
using Markdig;

namespace Billiards.Web.Services;

public sealed partial class MarkdownService : IMarkdownService
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .DisableHtml()
        .Build();

    public string ToSafeHtml(string? markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown)) return string.Empty;

        var html = Markdown.ToHtml(markdown, Pipeline);
        return LinkAttributeRegex().Replace(html, match =>
        {
            var value = WebUtility.HtmlDecode(match.Groups[3].Value).Trim();
            return IsSafeUrl(value) ? match.Value : string.Empty;
        });
    }

    private static bool IsSafeUrl(string value)
    {
        if (value.StartsWith('#') || value.StartsWith('/')) return !value.StartsWith("//");
        if (!Uri.TryCreate(value, UriKind.RelativeOrAbsolute, out var uri)) return false;
        if (!uri.IsAbsoluteUri) return true;

        return uri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) ||
               uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
               uri.Scheme.Equals(Uri.UriSchemeMailto, StringComparison.OrdinalIgnoreCase);
    }

    [GeneratedRegex("\\s(href|src)=(['\"])(.*?)\\2", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LinkAttributeRegex();
}

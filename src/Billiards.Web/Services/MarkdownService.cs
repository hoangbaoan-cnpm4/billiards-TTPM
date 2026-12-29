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

        var html = Markdown.ToHtml(NormalizePastedIndentation(markdown), Pipeline);
        return LinkAttributeRegex().Replace(html, match =>
        {
            var value = WebUtility.HtmlDecode(match.Groups[3].Value).Trim();
            return IsSafeUrl(value) ? match.Value : string.Empty;
        });
    }

    internal static string NormalizePastedIndentation(string markdown)
    {
        var lines = markdown.Replace("\r\n", "\n").Split('\n');
        var inFence = false;

        for (var i = 0; i < lines.Length; i++)
        {
            var trimmedStart = lines[i].TrimStart();
            if (trimmedStart.StartsWith("```", StringComparison.Ordinal))
            {
                inFence = !inFence;
                continue;
            }

            if (inFence || string.IsNullOrWhiteSpace(lines[i]))
            {
                continue;
            }

            var collapsedListItem = CollapseLooseListMarker(trimmedStart);
            if (collapsedListItem is not null)
            {
                lines[i] = collapsedListItem;
                continue;
            }

            var indent = lines[i].Length - trimmedStart.Length;
            var looksIndented = lines[i].StartsWith('\t') || indent >= 3;
            if (!looksIndented || IsMarkdownStructure(trimmedStart))
            {
                continue;
            }

            lines[i] = trimmedStart;
        }

        return string.Join('\n', lines);
    }

    private static string? CollapseLooseListMarker(string trimmedStart)
    {
        var match = LooseListMarkerRegex().Match(trimmedStart);
        return match.Success ? $"{match.Groups[1].Value} {match.Groups[2].Value.Trim()}" : null;
    }

    private static bool IsMarkdownStructure(string trimmedStart) =>
        trimmedStart.StartsWith("- ", StringComparison.Ordinal) ||
        trimmedStart.StartsWith("* ", StringComparison.Ordinal) ||
        trimmedStart.StartsWith("+ ", StringComparison.Ordinal) ||
        trimmedStart.StartsWith("> ", StringComparison.Ordinal) ||
        ListItemRegex().IsMatch(trimmedStart);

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

    [GeneratedRegex(@"^\d+\.\s", RegexOptions.CultureInvariant)]
    private static partial Regex ListItemRegex();

    [GeneratedRegex(@"^([-*+]|\d+\.)\s{2,}(\S.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex LooseListMarkerRegex();
}

namespace Billiards.Web.Services;

public interface IMarkdownService
{
    string ToSafeHtml(string? markdown);
}

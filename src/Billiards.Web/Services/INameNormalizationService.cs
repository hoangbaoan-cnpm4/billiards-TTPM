namespace Billiards.Web.Services
{
    public interface INameNormalizationService
    {
        string NormalizeName(string? input);
        string CreateSearchName(string normalizedName);
        int CalculateLevenshteinDistance(string source, string target);
    }
}

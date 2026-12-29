using System;
using System.Text;
using System.Text.RegularExpressions;

namespace Billiards.Web.Services
{
    public class NameNormalizationService : INameNormalizationService
    {
        public string NormalizeName(string? input)
        {
            if (string.IsNullOrWhiteSpace(input)) return string.Empty;

            // 1. Form C
            var normalized = input.Normalize(NormalizationForm.FormC);
            // 2. Trim
            normalized = normalized.Trim();
            // 3. Replace multiple spaces with one
            normalized = Regex.Replace(normalized, @"\s+", " ");
            // 4. To lower invariant
            return normalized.ToLowerInvariant();
        }

        public string CreateSearchName(string normalizedName)
        {
            if (string.IsNullOrWhiteSpace(normalizedName)) return string.Empty;

            var result = new StringBuilder();
            
            // Remove diacritics and convert 'đ' to 'd'
            foreach (var c in normalizedName)
            {
                if (c == 'đ' || c == 'Đ')
                {
                    result.Append('d');
                    continue;
                }

                // Decompose to Form D to separate base characters and diacritics
                var decomposed = c.ToString().Normalize(NormalizationForm.FormD);
                foreach (var dc in decomposed)
                {
                    var category = System.Globalization.CharUnicodeInfo.GetUnicodeCategory(dc);
                    if (category != System.Globalization.UnicodeCategory.NonSpacingMark)
                    {
                        result.Append(dc);
                    }
                }
            }

            return result.ToString().Normalize(NormalizationForm.FormC);
        }

        public int CalculateLevenshteinDistance(string source, string target)
        {
            if (string.IsNullOrEmpty(source)) return target?.Length ?? 0;
            if (string.IsNullOrEmpty(target)) return source.Length;

            var distances = new int[source.Length + 1, target.Length + 1];

            for (int i = 0; i <= source.Length; i++) distances[i, 0] = i;
            for (int j = 0; j <= target.Length; j++) distances[0, j] = j;

            for (int i = 1; i <= source.Length; i++)
            {
                for (int j = 1; j <= target.Length; j++)
                {
                    int cost = target[j - 1] == source[i - 1] ? 0 : 1;
                    distances[i, j] = Math.Min(
                        Math.Min(distances[i - 1, j] + 1, distances[i, j - 1] + 1),
                        distances[i - 1, j - 1] + cost);
                }
            }
            return distances[source.Length, target.Length];
        }
    }
}

using Xunit;
using Billiards.Web.Services;

namespace Billiards.Tests.Services
{
    public class NameNormalizationServiceTests
    {
        private readonly INameNormalizationService _service;

        public NameNormalizationServiceTests()
        {
            _service = new NameNormalizationService();
        }

        [Theory]
        [InlineData("Nguyễn Văn A", "nguyễn văn a")]
        [InlineData("  Trần    Thị  B  ", "trần thị b")]
        [InlineData("Lê QUANG ĐẠO", "lê quang đạo")]
        [InlineData("Đặng Thái Sơn", "đặng thái sơn")]
        [InlineData("", "")]
        [InlineData(null, "")]
        public void NormalizeName_ShouldRemoveExtraSpacesAndLowerCase(string? input, string expected)
        {
            var result = _service.NormalizeName(input);
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("nguyễn văn a", "nguyen van a")]
        [InlineData("trần thị b", "tran thi b")]
        [InlineData("đặng thái sơn", "dang thai son")]
        public void CreateSearchName_ShouldRemoveDiacritics(string input, string expected)
        {
            var result = _service.CreateSearchName(input);
            Assert.Equal(expected, result); 
        }

        [Theory]
        [InlineData("kitten", "sitting", 3)]
        [InlineData("flaw", "lawn", 2)]
        [InlineData("hello", "hello", 0)]
        [InlineData("", "a", 1)]
        [InlineData("a", "", 1)]
        public void CalculateLevenshteinDistance_ShouldReturnCorrectDistance(string source, string target, int expectedDistance)
        {
            var result = _service.CalculateLevenshteinDistance(source, target);
            Assert.Equal(expectedDistance, result);
        }
    }
}

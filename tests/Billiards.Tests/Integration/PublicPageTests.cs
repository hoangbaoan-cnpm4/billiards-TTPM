using System.Net;

namespace Billiards.Tests.Integration;

public sealed class PublicPageTests
{
    [Fact]
    public async Task UnknownRoute_ReturnsFriendlyNotFoundPage()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateUnauthenticatedClient();

        var response = await client.GetAsync("/this-page-does-not-exist");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("Không tìm thấy trang", body);
        Assert.Contains("Về trang chủ", body);
    }

    [Fact]
    public async Task PrivacyPage_ShowsVietnamesePolicy()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateUnauthenticatedClient();

        var response = await client.GetAsync("/Privacy");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Chính sách bảo mật", body);
        Assert.DoesNotContain("Use this page to detail your site", body);
    }

    [Fact]
    public async Task AccessDenied_Anonymous_DoesNotClaimUserIsLoggedIn()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateUnauthenticatedClient();

        var response = await client.GetAsync("/account/access-denied");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Bạn cần đăng nhập", body);
        Assert.DoesNotContain("đã đăng nhập nhưng không có quyền", body);
    }

    [Fact]
    public async Task ManagementLayout_IncludesMobileAdminLinks()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateAuthenticatedClient("admin-id", "admin");

        var response = await client.GetAsync("/management");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("/management/accounts", body);
        Assert.Contains("/management/audit", body);
        Assert.Contains("data-theme-toggle", body);
    }

    [Fact]
    public async Task CreateTournamentForm_UsesTournamentLocalTime()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateAuthenticatedClient("admin-id", "admin");

        var response = await client.GetAsync("/management/tournaments/create");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Bangkok");
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, timeZone);
        Assert.Contains(localNow.ToString("yyyy-MM-dd"), body);
        Assert.DoesNotContain("Registration close time must be after open time.", body);
    }
}

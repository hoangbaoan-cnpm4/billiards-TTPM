using System.Net;
using Billiards.Web.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using System.Text.RegularExpressions;

namespace Billiards.Tests.Integration;

public sealed class ChangePasswordTests
{
    [Fact]
    public async Task OnPostAsync_WithCorrectCurrentPassword_ChangesPasswordSuccessfully()
    {
        using var factory = new TestWebApplicationFactory();
        var user = await GetBootstrapUserAsync(factory);
        using var client = factory.CreateAuthenticatedClient(user.Id, user.UserName!);

        var response = await PostAsync(client, TestWebApplicationFactory.BootstrapPassword, "NewPassword!456");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/account/profile", response.Headers.Location?.OriginalString, StringComparison.OrdinalIgnoreCase);
        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var updatedUser = await userManager.FindByIdAsync(user.Id);
        Assert.NotNull(updatedUser);
        Assert.True(await userManager.CheckPasswordAsync(updatedUser, "NewPassword!456"));
    }

    [Fact]
    public async Task OnPostAsync_WithWrongCurrentPassword_ReturnsModelError()
    {
        using var factory = new TestWebApplicationFactory();
        var user = await GetBootstrapUserAsync(factory);
        using var client = factory.CreateAuthenticatedClient(user.Id, user.UserName!);

        var response = await PostAsync(client, "WrongPassword!123", "NewPassword!456");
        var body = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("không đúng", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Incorrect password", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task OnPostAsync_WithNewPasswordTooShort_ReturnsValidationError()
    {
        using var factory = new TestWebApplicationFactory();
        var user = await GetBootstrapUserAsync(factory);
        using var client = factory.CreateAuthenticatedClient(user.Id, user.UserName!);

        var response = await PostAsync(client, TestWebApplicationFactory.BootstrapPassword, "Abc1@");
        var body = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("ít nhất 12 ký tự", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task OnPostAsync_WithNewPasswordSameAsCurrent_ReturnsModelError()
    {
        using var factory = new TestWebApplicationFactory();
        var user = await GetBootstrapUserAsync(factory);
        using var client = factory.CreateAuthenticatedClient(user.Id, user.UserName!);

        var response = await PostAsync(
            client,
            TestWebApplicationFactory.BootstrapPassword,
            TestWebApplicationFactory.BootstrapPassword);
        var body = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("không được trùng", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task OnGetAsync_Unauthenticated_RedirectsToLogin()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateUnauthenticatedClient();

        var response = await client.GetAsync("/account/change-password");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/account/login", response.Headers.Location?.OriginalString);
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string currentPassword, string newPassword)
    {
        var getResponse = await client.GetAsync("/account/change-password");
        getResponse.EnsureSuccessStatusCode();
        var html = await getResponse.Content.ReadAsStringAsync();
        var tokenMatch = Regex.Match(
            html,
            "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"",
            RegexOptions.IgnoreCase);
        Assert.True(tokenMatch.Success, "Không tìm thấy antiforgery token trong form đổi mật khẩu.");

        return await client.PostAsync("/account/change-password", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.CurrentPassword"] = currentPassword,
            ["Input.NewPassword"] = newPassword,
            ["Input.ConfirmNewPassword"] = newPassword,
            ["__RequestVerificationToken"] = WebUtility.HtmlDecode(tokenMatch.Groups[1].Value)
        }));
    }

    private static async Task<AppUser> GetBootstrapUserAsync(TestWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        return await userManager.FindByNameAsync(TestWebApplicationFactory.BootstrapUserName)
            ?? throw new InvalidOperationException("Bootstrap user was not created.");
    }
}

using System.Net;
using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Billiards.Tests.Integration;

public sealed class ProfilePageTests
{
    [Fact]
    public async Task Profile_Unauthenticated_RedirectsToLogin()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateUnauthenticatedClient();

        var response = await client.GetAsync("/account/profile");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/account/login", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Profile_Authenticated_Returns200WithUserName()
    {
        using var factory = new TestWebApplicationFactory();
        var user = await GetBootstrapUserAsync(factory);
        using var client = factory.CreateAuthenticatedClient(user.Id, user.UserName!);

        var response = await client.GetAsync("/account/profile");
        var body = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(TestWebApplicationFactory.BootstrapUserName, body);
    }

    [Fact]
    public async Task Profile_WithLinkedAthlete_ShowsAthleteLink()
    {
        using var factory = new TestWebApplicationFactory();
        AppUser user;
        using (var scope = factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            user = await userManager.FindByNameAsync(TestWebApplicationFactory.BootstrapUserName)
                ?? throw new InvalidOperationException("Bootstrap user was not created.");
            var athlete = new Athlete
            {
                DisplayName = "VĐV liên kết",
                NormalizedName = "vdv lien ket",
                SearchName = "vdv lien ket",
                InternalNameKey = Guid.NewGuid().ToString("N")
            };
            context.Athletes.Add(athlete);
            await context.SaveChangesAsync();
            user.LinkedAthleteId = athlete.Id;
            var updateResult = await userManager.UpdateAsync(user);
            Assert.True(updateResult.Succeeded);
        }

        using var client = factory.CreateAuthenticatedClient(user.Id, user.UserName!);
        var response = await client.GetAsync("/account/profile");
        var body = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("VĐV liên kết", body);
        Assert.Contains($"/athletes/{user.LinkedAthleteId}", body, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<AppUser> GetBootstrapUserAsync(TestWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        return await userManager.FindByNameAsync(TestWebApplicationFactory.BootstrapUserName)
            ?? throw new InvalidOperationException("Bootstrap user was not created.");
    }
}

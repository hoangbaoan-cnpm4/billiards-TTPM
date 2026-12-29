using System.Security.Claims;
using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace Billiards.Tests.Data;

public sealed class AutomaticAuditTests
{
    [Fact]
    public async Task SaveChanges_AuditsCreateUpdateAndDeleteWithGeneratedKey()
    {
        await using var context = CreateContext();
        var athlete = new Athlete
        {
            DisplayName = "Nguyễn Văn A",
            NormalizedName = "nguyễn văn a",
            SearchName = "nguyen van a",
            InternalNameKey = Guid.NewGuid().ToString("N")
        };

        context.Athletes.Add(athlete);
        Assert.Equal(1, await context.SaveChangesAsync());
        athlete.DisplayName = "Nguyễn Văn B";
        Assert.Equal(1, await context.SaveChangesAsync());
        context.Athletes.Remove(athlete);
        Assert.Equal(1, await context.SaveChangesAsync());

        var logs = await context.AuditLogs.OrderBy(log => log.Id).ToListAsync();
        Assert.Equal(["EntityCreated", "EntityUpdated", "EntityDeleted"], logs.Select(log => log.Action));
        Assert.All(logs, log => Assert.Equal(athlete.Id.ToString(), log.EntityId));
        Assert.All(logs, log => Assert.Equal("admin", log.UserName));
    }

    [Fact]
    public async Task SaveChanges_UsesAppUserNameWhenRequestIsAnonymous()
    {
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity())
        };
        await using var context = CreateContext(httpContext);
        var user = new AppUser
        {
            Id = "user-1",
            UserName = "admin",
            NormalizedUserName = "ADMIN"
        };
        context.Users.Add(user);
        await context.SaveChangesAsync();

        user.AccessFailedCount = 1;
        await context.SaveChangesAsync();

        var logs = await context.AuditLogs.OrderBy(log => log.Id).ToListAsync();
        Assert.All(logs, log => Assert.Equal("admin", log.UserName));
        Assert.All(logs, log => Assert.Equal("user-1", log.UserId));
    }

    [Fact]
    public async Task SaveChanges_DoesNotAuditSensitiveIdentityValues()
    {
        await using var context = CreateContext();
        context.Users.Add(new AppUser
        {
            UserName = "operator",
            NormalizedUserName = "OPERATOR",
            PasswordHash = "very-secret-password-hash",
            SecurityStamp = "very-secret-stamp"
        });

        await context.SaveChangesAsync();

        var log = await context.AuditLogs.SingleAsync(item => item.EntityType == nameof(AppUser));
        Assert.DoesNotContain("very-secret", log.NewValuesJson ?? string.Empty);
        Assert.DoesNotContain("PasswordHash", log.NewValuesJson ?? string.Empty);
        Assert.DoesNotContain("SecurityStamp", log.NewValuesJson ?? string.Empty);
    }

    private static AppDbContext CreateContext(HttpContext? httpContext = null)
    {
        httpContext ??= new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, "admin-id"),
                new Claim(ClaimTypes.Name, "admin")
            ], "Test"))
        };
        var accessor = new HttpContextAccessor { HttpContext = httpContext };
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new AppDbContext(options, accessor);
    }
}

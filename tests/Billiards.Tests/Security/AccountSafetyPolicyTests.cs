using Billiards.Web.Domain.Entities;
using Billiards.Web.Security;

namespace Billiards.Tests.Security;

public sealed class AccountSafetyPolicyTests
{
    [Fact]
    public void WouldLockLastActiveAdmin_BlocksOnlyRemainingActiveAdmin()
    {
        var now = DateTimeOffset.UtcNow;
        var active = new AppUser { Id = "active" };
        var locked = new AppUser { Id = "locked", LockoutEnd = DateTimeOffset.MaxValue };

        var blocked = AccountSafetyPolicy.WouldLockLastActiveAdmin(active, [active, locked], now);

        Assert.True(blocked);
    }

    [Fact]
    public void WouldLockLastActiveAdmin_AllowsLockWhenAnotherAdminIsActive()
    {
        var now = DateTimeOffset.UtcNow;
        var first = new AppUser { Id = "first" };
        var second = new AppUser { Id = "second" };

        var blocked = AccountSafetyPolicy.WouldLockLastActiveAdmin(first, [first, second], now);

        Assert.False(blocked);
    }
}

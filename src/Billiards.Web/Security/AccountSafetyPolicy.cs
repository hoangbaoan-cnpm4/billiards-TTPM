using Billiards.Web.Domain.Entities;

namespace Billiards.Web.Security;

public static class AccountSafetyPolicy
{
    public static bool WouldLockLastActiveAdmin(
        AppUser target,
        IEnumerable<AppUser> admins,
        DateTimeOffset now)
    {
        var activeAdminIds = admins
            .Where(admin => !admin.LockoutEnd.HasValue || admin.LockoutEnd <= now)
            .Select(admin => admin.Id)
            .ToHashSet(StringComparer.Ordinal);
        return activeAdminIds.Contains(target.Id) && activeAdminIds.Count == 1;
    }
}

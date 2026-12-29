using Billiards.Web.Domain.Entities;
using Billiards.Web.Services;
using Billiards.Web.Security;
using Billiards.Web.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Billiards.Web.Pages.Management.Accounts
{
    public class IndexModel : PageModel
    {
        private static readonly SemaphoreSlim LockoutMutationGate = new(1, 1);
        private readonly UserManager<AppUser> _userManager;
        private readonly IAuditLogService _auditLogService;
        private readonly AppDbContext _context;

        public IndexModel(
            UserManager<AppUser> userManager,
            IAuditLogService auditLogService,
            AppDbContext context)
        {
            _userManager = userManager;
            _auditLogService = auditLogService;
            _context = context;
        }

        public List<AppUser> Users { get; set; } = new();
        public string CurrentUserId { get; set; } = string.Empty;
        public HashSet<string> ProtectedAdminUserIds { get; set; } = new(StringComparer.Ordinal);
        public List<Athlete> Athletes { get; set; } = new();
        public Dictionary<string, string> UserRoles { get; set; } = new(StringComparer.Ordinal);

        public async Task<IActionResult> OnGetAsync()
        {
            Users = await _userManager.Users.ToListAsync();
            foreach (var user in Users)
            {
                var roles = await _userManager.GetRolesAsync(user);
                UserRoles[user.Id] = roles.Count == 0 ? "—" : string.Join(", ", roles.OrderBy(role => role));
            }
            Athletes = await _context.Athletes
                .AsNoTracking()
                .Where(athlete => !athlete.IsMerged && athlete.IsActive)
                .OrderBy(athlete => athlete.DisplayName)
                .ToListAsync();
            CurrentUserId = _userManager.GetUserId(User) ?? string.Empty;
            var admins = await _userManager.GetUsersInRoleAsync(AppRoles.Admin);
            var now = DateTimeOffset.UtcNow;
            ProtectedAdminUserIds = admins
                .Where(admin => AccountSafetyPolicy.WouldLockLastActiveAdmin(admin, admins, now))
                .Select(admin => admin.Id)
                .ToHashSet(StringComparer.Ordinal);
            return Page();
        }

        public async Task<IActionResult> OnPostToggleLockAsync(string id)
        {
            await LockoutMutationGate.WaitAsync(HttpContext.RequestAborted);
            try
            {
                var user = await _userManager.FindByIdAsync(id);
                if (user == null) return NotFound();

                if (user.Id == _userManager.GetUserId(User))
                {
                    TempData["Error"] = "Bạn không thể tự khóa tài khoản của chính mình.";
                    return RedirectToPage();
                }

                var isCurrentlyLocked = await _userManager.IsLockedOutAsync(user);

                if (isCurrentlyLocked)
                {
                    var result = await _userManager.SetLockoutEndDateAsync(user, null);
                    if (!result.Succeeded)
                    {
                        TempData["Error"] = string.Join(" ", result.Errors.Select(error => error.Description));
                        return RedirectToPage();
                    }
                    await _auditLogService.LogAsync("UNLOCK_ACCOUNT", "AppUser", user.Id, $"Unlocked account {user.UserName}");
                    TempData["Message"] = $"Đã mở khóa tài khoản {user.UserName}";
                }
                else
                {
                    if (await _userManager.IsInRoleAsync(user, AppRoles.Admin))
                    {
                        var admins = await _userManager.GetUsersInRoleAsync(AppRoles.Admin);
                        if (AccountSafetyPolicy.WouldLockLastActiveAdmin(user, admins, DateTimeOffset.UtcNow))
                        {
                            TempData["Error"] = "Không thể khóa tài khoản Admin đang hoạt động cuối cùng.";
                            return RedirectToPage();
                        }
                    }

                    var result = await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);
                    if (!result.Succeeded)
                    {
                        TempData["Error"] = string.Join(" ", result.Errors.Select(error => error.Description));
                        return RedirectToPage();
                    }
                    await _auditLogService.LogAsync("LOCK_ACCOUNT", "AppUser", user.Id, $"Locked account {user.UserName}");
                    TempData["Message"] = $"Đã khóa tài khoản {user.UserName}";
                }

                return RedirectToPage();
            }
            finally
            {
                LockoutMutationGate.Release();
            }
        }

        public async Task<IActionResult> OnPostLinkAthleteAsync(string userId, Guid? athleteId)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user is null) return NotFound();

            if (athleteId.HasValue)
            {
                var athleteIsValid = await _context.Athletes
                    .AnyAsync(athlete => athlete.Id == athleteId.Value && !athlete.IsMerged && athlete.IsActive);
                if (!athleteIsValid)
                {
                    TempData["ErrorMessage"] = "Vận động viên không hợp lệ.";
                    return RedirectToPage();
                }
            }

            user.LinkedAthleteId = athleteId;
            var updateResult = await _userManager.UpdateAsync(user);
            if (!updateResult.Succeeded)
            {
                TempData["ErrorMessage"] = string.Join(" ", updateResult.Errors.Select(error => error.Description));
                return RedirectToPage();
            }

            await _auditLogService.LogAsync(
                "LINK_ATHLETE_TO_ACCOUNT",
                "AppUser",
                user.Id,
                $"Admin liên kết tài khoản {user.UserName} với VĐV {athleteId?.ToString() ?? "none"}");
            TempData["SuccessMessage"] = athleteId.HasValue
                ? "Đã liên kết VĐV."
                : "Đã hủy liên kết VĐV.";
            return RedirectToPage();
        }
    }
}

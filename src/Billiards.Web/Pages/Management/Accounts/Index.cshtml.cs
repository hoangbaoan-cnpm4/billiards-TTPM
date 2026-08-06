using Billiards.Web.Domain.Entities;
using Billiards.Web.Services;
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
        private readonly UserManager<AppUser> _userManager;
        private readonly IAuditLogService _auditLogService;

        public IndexModel(UserManager<AppUser> userManager, IAuditLogService auditLogService)
        {
            _userManager = userManager;
            _auditLogService = auditLogService;
        }

        public List<AppUser> Users { get; set; } = new();
        public string CurrentUserId { get; set; }

        public async Task<IActionResult> OnGetAsync()
        {
            Users = await _userManager.Users.ToListAsync();
            CurrentUserId = _userManager.GetUserId(User);
            return Page();
        }

        public async Task<IActionResult> OnPostToggleLockAsync(string id)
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
                await _userManager.SetLockoutEndDateAsync(user, null);
                await _auditLogService.LogAsync("UNLOCK_ACCOUNT", "AppUser", user.Id, $"Unlocked account {user.UserName}");
                TempData["Message"] = $"Đã mở khóa tài khoản {user.UserName}";
            }
            else
            {
                await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);
                await _auditLogService.LogAsync("LOCK_ACCOUNT", "AppUser", user.Id, $"Locked account {user.UserName}");
                TempData["Message"] = $"Đã khóa tài khoản {user.UserName}";
            }

            return RedirectToPage();
        }
    }
}

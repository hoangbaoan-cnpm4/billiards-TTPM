using Billiards.Web.Domain.Entities;
using Billiards.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;

namespace Billiards.Web.Pages.Management.Accounts
{
    public class ResetPasswordModel : PageModel
    {
        private readonly UserManager<AppUser> _userManager;
        private readonly IAuditLogService _auditLogService;

        public ResetPasswordModel(UserManager<AppUser> userManager, IAuditLogService auditLogService)
        {
            _userManager = userManager;
            _auditLogService = auditLogService;
        }

        [BindProperty]
        public InputModel Input { get; set; } = new();

        public AppUser TargetUser { get; set; } = null!;

        public class InputModel
        {
            [Required]
            public string UserId { get; set; } = string.Empty;

            [Required(ErrorMessage = "Mật khẩu mới không được để trống")]
            [StringLength(100, MinimumLength = 12, ErrorMessage = "Mật khẩu phải có ít nhất 12 ký tự")]
            [DataType(DataType.Password)]
            public string NewPassword { get; set; } = string.Empty;

            [DataType(DataType.Password)]
            [Display(Name = "Xác nhận mật khẩu mới")]
            [Required(ErrorMessage = "Xác nhận mật khẩu không được để trống")]
            [Compare("NewPassword", ErrorMessage = "Mật khẩu và mật khẩu xác nhận không khớp.")]
            public string ConfirmPassword { get; set; } = string.Empty;
        }

        public async Task<IActionResult> OnGetAsync(string id)
        {
            if (string.IsNullOrEmpty(id)) return NotFound();

            var targetUser = await _userManager.FindByIdAsync(id);
            if (targetUser == null) return NotFound();
            TargetUser = targetUser;

            Input.UserId = id;
            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            var targetUser = await _userManager.FindByIdAsync(Input.UserId);
            if (targetUser == null) return NotFound();
            TargetUser = targetUser;

            if (!ModelState.IsValid)
            {
                return Page();
            }

            var token = await _userManager.GeneratePasswordResetTokenAsync(TargetUser);
            var result = await _userManager.ResetPasswordAsync(TargetUser, token, Input.NewPassword);

            if (result.Succeeded)
            {
                await _auditLogService.LogAsync("RESET_PASSWORD", "AppUser", TargetUser.Id, $"Reset password for account {TargetUser.UserName}");
                TempData["Message"] = $"Đã đặt lại mật khẩu thành công cho tài khoản {TargetUser.UserName}";
                return RedirectToPage("Index");
            }

            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return Page();
        }
    }
}

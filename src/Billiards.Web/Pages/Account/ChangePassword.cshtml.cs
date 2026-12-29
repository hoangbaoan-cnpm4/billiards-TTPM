using System.ComponentModel.DataAnnotations;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Billiards.Web.Pages.Account;

[Authorize]
public class ChangePasswordModel : PageModel
{
    private readonly UserManager<AppUser> _userManager;
    private readonly SignInManager<AppUser> _signInManager;
    private readonly IAuditLogService _auditLogService;

    public ChangePasswordModel(
        UserManager<AppUser> userManager,
        SignInManager<AppUser> signInManager,
        IAuditLogService auditLogService)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _auditLogService = auditLogService;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public class InputModel
    {
        [Required(ErrorMessage = "Mật khẩu hiện tại không được để trống")]
        [DataType(DataType.Password)]
        public string CurrentPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Mật khẩu mới không được để trống")]
        [StringLength(100, MinimumLength = 12, ErrorMessage = "Mật khẩu phải có ít nhất 12 ký tự")]
        [DataType(DataType.Password)]
        public string NewPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Xác nhận mật khẩu không được để trống")]
        [DataType(DataType.Password)]
        [Compare(nameof(NewPassword), ErrorMessage = "Mật khẩu mới và xác nhận không khớp")]
        public string ConfirmNewPassword { get; set; } = string.Empty;
    }

    public IActionResult OnGet() => Page();

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();

        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();

        if (await _userManager.CheckPasswordAsync(user, Input.NewPassword))
        {
            ModelState.AddModelError("Input.NewPassword", "Mật khẩu mới không được trùng với mật khẩu hiện tại.");
            return Page();
        }

        var result = await _userManager.ChangePasswordAsync(user, Input.CurrentPassword, Input.NewPassword);
        if (!result.Succeeded)
        {
            var hasPasswordMismatch = result.Errors.Any(error => error.Code == "PasswordMismatch");
            foreach (var error in result.Errors.Where(error => error.Code != "PasswordMismatch"))
                ModelState.AddModelError(string.Empty, error.Description);

            if (hasPasswordMismatch)
                ModelState.AddModelError("Input.CurrentPassword", "Mật khẩu hiện tại không đúng.");

            return Page();
        }

        await _signInManager.RefreshSignInAsync(user);
        await _auditLogService.LogAsync(
            "CHANGE_PASSWORD_SELF",
            "AppUser",
            user.Id,
            $"User {user.UserName} tự đổi mật khẩu thành công.");

        TempData["SuccessMessage"] = "Đổi mật khẩu thành công!";
        return RedirectToPage("/Account/Profile");
    }
}

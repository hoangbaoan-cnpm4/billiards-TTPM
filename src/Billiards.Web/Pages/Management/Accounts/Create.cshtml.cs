using Billiards.Web.Domain.Entities;
using Billiards.Web.Security;
using Billiards.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;

namespace Billiards.Web.Pages.Management.Accounts
{
    public class CreateModel : PageModel
    {
        private readonly UserManager<AppUser> _userManager;
        private readonly IAuditLogService _auditLogService;

        public CreateModel(UserManager<AppUser> userManager, IAuditLogService auditLogService)
        {
            _userManager = userManager;
            _auditLogService = auditLogService;
        }

        [BindProperty]
        public InputModel Input { get; set; } = new();

        public class InputModel
        {
            [Required(ErrorMessage = "Tên đăng nhập không được để trống")]
            [StringLength(50, MinimumLength = 3)]
            public string Username { get; set; } = string.Empty;

            [Required(ErrorMessage = "Mật khẩu không được để trống")]
            [StringLength(100, MinimumLength = 12, ErrorMessage = "Mật khẩu phải có ít nhất 12 ký tự")]
            [DataType(DataType.Password)]
            public string Password { get; set; } = string.Empty;

            [Required]
            public string Role { get; set; } = AppRoles.Referee;

            [DataType(DataType.Password)]
            [Display(Name = "Xác nhận mật khẩu")]
            [Required(ErrorMessage = "Xác nhận mật khẩu không được để trống")]
            [Compare("Password", ErrorMessage = "Mật khẩu và mật khẩu xác nhận không khớp.")]
            public string ConfirmPassword { get; set; } = string.Empty;
        }

        public void OnGet()
        {
        }

        public async Task<IActionResult> OnPostAsync()
        {
            if (!ModelState.IsValid)
            {
                return Page();
            }

            if (!AppRoles.All.Contains(Input.Role))
            {
                ModelState.AddModelError(nameof(Input.Role), "Vai trò không hợp lệ.");
                return Page();
            }

            var user = new AppUser { UserName = Input.Username, EmailConfirmed = true };
            var result = await _userManager.CreateAsync(user, Input.Password);

            if (result.Succeeded)
            {
                var roleResult = await _userManager.AddToRoleAsync(user, Input.Role);
                if (!roleResult.Succeeded)
                {
                    await _userManager.DeleteAsync(user);
                    foreach (var error in roleResult.Errors)
                    {
                        ModelState.AddModelError(string.Empty, error.Description);
                    }
                    return Page();
                }

                await _auditLogService.LogAsync("CREATE_ACCOUNT", "AppUser", user.Id, $"Created new account {user.UserName} with role {Input.Role}");
                TempData["Message"] = $"Đã tạo thành công tài khoản {user.UserName}";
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

using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Billiards.Web.Pages.Account;

[Authorize]
public class ProfileModel : PageModel
{
    private readonly UserManager<AppUser> _userManager;
    private readonly AppDbContext _context;

    public ProfileModel(UserManager<AppUser> userManager, AppDbContext context)
    {
        _userManager = userManager;
        _context = context;
    }

    public string UserName { get; private set; } = string.Empty;
    public string? DisplayName { get; private set; }
    public IList<string> Roles { get; private set; } = new List<string>();
    public Guid? LinkedAthleteId { get; private set; }
    public string? LinkedAthleteName { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();

        UserName = user.UserName ?? string.Empty;
        DisplayName = user.DisplayName;
        Roles = await _userManager.GetRolesAsync(user);
        LinkedAthleteId = user.LinkedAthleteId;

        if (LinkedAthleteId.HasValue)
        {
            LinkedAthleteName = await _context.Athletes
                .AsNoTracking()
                .Where(athlete => athlete.Id == LinkedAthleteId.Value && !athlete.IsMerged)
                .Select(athlete => athlete.DisplayName)
                .FirstOrDefaultAsync();
        }

        return Page();
    }
}

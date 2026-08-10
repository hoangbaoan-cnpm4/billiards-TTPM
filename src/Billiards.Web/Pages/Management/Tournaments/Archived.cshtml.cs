using System.Security.Claims;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Billiards.Web.Pages.Management.Tournaments;

public class ArchivedModel : PageModel
{
    private readonly ITournamentArchiveService _archiveService;

    public ArchivedModel(ITournamentArchiveService archiveService)
    {
        _archiveService = archiveService;
    }

    public IReadOnlyList<Tournament> Tournaments { get; private set; } = Array.Empty<Tournament>();

    public async Task OnGetAsync()
    {
        Tournaments = await _archiveService.GetArchivedAsync();
    }

    public async Task<IActionResult> OnPostRestoreAsync(int id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        var result = await _archiveService.RestoreAsync(id, userId);
        TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] =
            result.Success ? "Đã khôi phục giải đấu." : result.ErrorMessage;
        return RedirectToPage();
    }
}

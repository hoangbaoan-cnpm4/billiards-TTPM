using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Extensions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using Billiards.Web.Services;

namespace Billiards.Web.Pages.Management.Tournaments
{
    public class DetailsModel : PageModel
    {
        private readonly AppDbContext _context;
        private readonly ITournamentArchiveService _archiveService;
        private readonly TournamentTimeZone _tournamentTimeZone;

        public DetailsModel(
            AppDbContext context,
            ITournamentArchiveService archiveService,
            TournamentTimeZone tournamentTimeZone)
        {
            _context = context;
            _archiveService = archiveService;
            _tournamentTimeZone = tournamentTimeZone;
        }

        public Tournament Tournament { get; set; } = null!;
        public int PendingRegistrationsCount { get; set; }
        public int EntrantsCount { get; set; }
        public int StagesCount { get; set; }
        public DateTime RegistrationOpenLocal { get; set; }
        public DateTime RegistrationCloseLocal { get; set; }
        public DateTime? ExpectedStartLocal { get; set; }
        public DateTime? ExpectedEndLocal { get; set; }

        public async Task<IActionResult> OnGetAsync(int id)
        {
            var tournament = await _context.Tournaments.FindAsync(id);
            if (tournament == null) return NotFound();

            Tournament = tournament;
            RegistrationOpenLocal = _tournamentTimeZone.ToLocal(tournament.RegistrationOpenAtUtc);
            RegistrationCloseLocal = _tournamentTimeZone.ToLocal(tournament.RegistrationCloseAtUtc);
            ExpectedStartLocal = tournament.ExpectedStartDate.HasValue
                ? _tournamentTimeZone.ToLocal(tournament.ExpectedStartDate.Value).Date
                : null;
            ExpectedEndLocal = tournament.ExpectedEndDate.HasValue
                ? _tournamentTimeZone.ToLocal(tournament.ExpectedEndDate.Value).Date
                : null;

            PendingRegistrationsCount = await _context.RegistrationRequests
                .CountAsync(r => r.TournamentId == id && r.Status == Domain.Enums.RegistrationRequestStatus.Pending);

            EntrantsCount = await _context.TournamentEntrants
                .CountAsync(e => e.TournamentId == id);

            StagesCount = await _context.TournamentStages
                .CountAsync(s => s.TournamentId == id);

            return Page();
        }

        public async Task<IActionResult> OnPostUpdateStatusAsync(int id, Billiards.Web.Domain.Enums.TournamentStatus status)
        {
            if (!Enum.IsDefined(status)) return BadRequest("Trạng thái giải đấu không hợp lệ.");

            var tournament = await _context.Tournaments.FindAsync(id);
            if (tournament == null) return NotFound();

            tournament.Status = status;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Trạng thái giải đấu đã được cập nhật thành: {status.GetDisplayName()}";
            return RedirectToPage(new { id });
        }

        public async Task<IActionResult> OnPostArchiveAsync(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            var result = await _archiveService.ArchiveAsync(id, userId);
            if (!result.Success)
            {
                TempData["ErrorMessage"] = result.ErrorMessage;
                return RedirectToPage(new { id });
            }

            TempData["SuccessMessage"] = "Giải đấu đã được lưu trữ.";
            return RedirectToPage("/Management/Tournaments/Index");
        }

    }
}

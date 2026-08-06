using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Extensions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Billiards.Web.Pages.Management.Tournaments
{
    public class DetailsModel : PageModel
    {
        private readonly AppDbContext _context;

        public DetailsModel(AppDbContext context)
        {
            _context = context;
        }

        public Tournament Tournament { get; set; } = null!;
        public int PendingRegistrationsCount { get; set; }
        public int EntrantsCount { get; set; }
        public int StagesCount { get; set; }

        public async Task<IActionResult> OnGetAsync(int id)
        {
            var tournament = await _context.Tournaments.FindAsync(id);
            if (tournament == null) return NotFound();

            Tournament = tournament;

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
            var tournament = await _context.Tournaments.FindAsync(id);
            if (tournament == null) return NotFound();

            tournament.Status = status;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Trạng thái giải đấu đã được cập nhật thành: {status.GetDisplayName()}";
            return RedirectToPage(new { id });
        }

        public async Task<IActionResult> OnPostSeedDummyDataAsync(int id)
        {
            var tournament = await _context.Tournaments.FindAsync(id);
            if (tournament == null) return NotFound();

            // Create 8 dummy athletes and entrants
            var random = new Random();
            for (int i = 1; i <= 8; i++)
            {
                var athlete = new Athlete
                {
                    DisplayName = $"Cơ thủ mẫu {i}",
                    NormalizedName = $"co thu mau {i}",
                    SearchName = $"co thu mau {i}",
                    InternalNameKey = $"cothumau{i}",
                    GlobalRating = random.Next(100, 500)
                };
                _context.Athletes.Add(athlete);
                
                var entrant = new TournamentEntrant
                {
                    Tournament = tournament,
                    RatingSnapshot = athlete.GlobalRating,
                    ProposedTier = random.Next(1, tournament.NumberOfTiers + 1),
                    FinalTier = random.Next(1, tournament.NumberOfTiers + 1)
                };
                entrant.Members.Add(new TournamentEntrantMember { Athlete = athlete });
                _context.TournamentEntrants.Add(entrant);
            }

            await _context.SaveChangesAsync();
            return RedirectToPage(new { id });
        }
    }
}

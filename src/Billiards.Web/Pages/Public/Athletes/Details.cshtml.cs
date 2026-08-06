using Billiards.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Billiards.Web.Pages.Public.Athletes
{
    public class DetailsModel : PageModel
    {
        private readonly AppDbContext _context;

        public DetailsModel(AppDbContext context)
        {
            _context = context;
        }

        public Domain.Entities.Athlete Athlete { get; set; } = null!;
        public int Rank { get; set; }
        
        public int TotalMatches { get; set; }
        public int TotalWins { get; set; }
        public int TotalLosses { get; set; }

        public IList<Domain.Entities.Match> RecentMatches { get; set; } = new List<Domain.Entities.Match>();
        public IList<Domain.Entities.Tournament> Tournaments { get; set; } = new List<Domain.Entities.Tournament>();

        public async Task<IActionResult> OnGetAsync(Guid id)
        {
            var athlete = await _context.Athletes.FindAsync(id);
            if (athlete == null || athlete.IsMerged) return NotFound();

            Athlete = athlete;

            // Calculate Rank
            Rank = await _context.Athletes
                .Where(a => !a.IsMerged && a.GlobalRating > athlete.GlobalRating)
                .CountAsync() + 1;

            // Get matches
            var entrants = await _context.TournamentEntrants
                .Where(e => e.Members.Any(m => m.AthleteId == id))
                .Select(e => e.Id)
                .ToListAsync();

            RecentMatches = await _context.Matches
                .Include(m => m.Player1).ThenInclude(p => p.Members).ThenInclude(mem => mem.Athlete)
                .Include(m => m.Player2).ThenInclude(p => p.Members).ThenInclude(mem => mem.Athlete)
                .Where(m => (m.Player1Id.HasValue && entrants.Contains(m.Player1Id.Value)) || 
                            (m.Player2Id.HasValue && entrants.Contains(m.Player2Id.Value)))
                .Where(m => m.Status == Domain.Enums.MatchStatus.Confirmed)
                .OrderByDescending(m => m.CompletedAtUtc)
                .Take(20)
                .ToListAsync();

            TotalMatches = await _context.Matches
                .Where(m => (m.Player1Id.HasValue && entrants.Contains(m.Player1Id.Value)) || 
                            (m.Player2Id.HasValue && entrants.Contains(m.Player2Id.Value)))
                .Where(m => m.Status == Domain.Enums.MatchStatus.Confirmed)
                .CountAsync();

            TotalWins = await _context.Matches
                .Where(m => (m.Player1Id.HasValue && entrants.Contains(m.Player1Id.Value)) || 
                            (m.Player2Id.HasValue && entrants.Contains(m.Player2Id.Value)))
                .Where(m => m.Status == Domain.Enums.MatchStatus.Confirmed && m.WinnerId.HasValue && entrants.Contains(m.WinnerId.Value))
                .CountAsync();
                
            TotalLosses = TotalMatches - TotalWins;
            if (TotalLosses < 0) TotalLosses = 0;

            // Get Tournaments
            Tournaments = await _context.TournamentEntrants
                .Where(e => e.Members.Any(m => m.AthleteId == id))
                .Select(e => e.Tournament)
                .Distinct()
                .OrderByDescending(t => t.ExpectedStartDate)
                .ToListAsync();

            return Page();
        }
    }
}

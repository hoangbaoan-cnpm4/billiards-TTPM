using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Billiards.Web.Pages.Management.Tournaments
{
    public class HandicapsModel : PageModel
    {
        private readonly AppDbContext _context;

        public HandicapsModel(AppDbContext context)
        {
            _context = context;
        }

        public Tournament Tournament { get; set; } = null!;
        
        // Dictionary key format: "StrongerTier_WeakerTier" -> Value: HandicapRacks
        [BindProperty]
        public Dictionary<string, int> HandicapMatrix { get; set; } = new();

        public async Task<IActionResult> OnGetAsync(int id)
        {
            var tournament = await _context.Tournaments.FindAsync(id);
            if (tournament == null) return NotFound();

            Tournament = tournament;

            var existingRules = await _context.TierHandicapRules
                .Where(r => r.TournamentId == id && r.StageId == null) // Default matrix
                .ToListAsync();

            // Initialize matrix
            for (int i = 1; i <= Tournament.NumberOfTiers; i++)
            {
                for (int j = i; j <= Tournament.NumberOfTiers; j++)
                {
                    string key = $"{i}_{j}";
                    var rule = existingRules.FirstOrDefault(r => r.StrongerTier == i && r.WeakerTier == j);
                    HandicapMatrix[key] = rule?.HandicapRacks ?? 0;
                }
            }

            return Page();
        }

        public async Task<IActionResult> OnPostAsync(int id)
        {
            var tournament = await _context.Tournaments.FindAsync(id);
            if (tournament == null) return NotFound();

            var expectedKeys = new HashSet<string>();
            for (var stronger = 1; stronger <= tournament.NumberOfTiers; stronger++)
            {
                for (var weaker = stronger; weaker <= tournament.NumberOfTiers; weaker++)
                {
                    expectedKeys.Add($"{stronger}_{weaker}");
                }
            }

            var minimumRace = await _context.TournamentStages
                .Where(stage => stage.TournamentId == id && stage.UseTournamentHandicapMatrix)
                .Select(stage => (int?)stage.Race)
                .MinAsync() ?? int.MaxValue;

            if (!expectedKeys.SetEquals(HandicapMatrix.Keys) ||
                HandicapMatrix.Values.Any(value => value < 0 || value >= minimumRace))
            {
                TempData["ErrorMessage"] = minimumRace == int.MaxValue
                    ? "Ma trận chấp không đúng cấu trúc hoặc có giá trị âm."
                    : $"Ma trận chấp không hợp lệ. Mỗi mức chấp phải từ 0 đến {minimumRace - 1} rack.";
                return RedirectToPage(new { id });
            }

            var existingRules = await _context.TierHandicapRules
                .Where(r => r.TournamentId == id && r.StageId == null)
                .ToListAsync();

            _context.TierHandicapRules.RemoveRange(existingRules);

            foreach (var kvp in HandicapMatrix)
            {
                var parts = kvp.Key.Split('_');
                if (parts.Length == 2 && int.TryParse(parts[0], out int stronger) && int.TryParse(parts[1], out int weaker) &&
                    stronger >= 1 && weaker >= stronger && weaker <= tournament.NumberOfTiers)
                {
                    _context.TierHandicapRules.Add(new TierHandicapRule
                    {
                        TournamentId = id,
                        StrongerTier = stronger,
                        WeakerTier = weaker,
                        HandicapRacks = kvp.Value
                    });
                }
            }

            await _context.SaveChangesAsync();
            return RedirectToPage(new { id });
        }
    }
}

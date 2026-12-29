using Billiards.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Billiards.Web.Services;

namespace Billiards.Web.Pages.Public.Athletes
{
    public class DetailsModel : PageModel
    {
        private readonly AppDbContext _context;
        private readonly IAthleteStatsService _statsService;

        public DetailsModel(AppDbContext context, IAthleteStatsService statsService)
        {
            _context = context;
            _statsService = statsService;
        }

        public Domain.Entities.Athlete Athlete { get; set; } = null!;
        public int Rank { get; set; }
        public AthleteStats? Stats { get; private set; }

        public async Task<IActionResult> OnGetAsync(Guid id)
        {
            var athlete = await _context.Athletes.FindAsync(id);
            if (athlete == null || athlete.IsMerged) return NotFound();

            Athlete = athlete;

            // Calculate Rank
            Rank = await _context.Athletes
                .Where(a => !a.IsMerged && a.GlobalRating > athlete.GlobalRating)
                .CountAsync() + 1;
            Stats = await _statsService.GetStatsAsync(id);

            return Page();
        }
    }
}

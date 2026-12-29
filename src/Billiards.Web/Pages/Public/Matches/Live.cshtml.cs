using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;

namespace Billiards.Web.Pages.Public.Matches
{
    public class LiveModel : PageModel
    {
        private readonly AppDbContext _context;

        public LiveModel(AppDbContext context)
        {
            _context = context;
        }

        public Match Match { get; set; } = null!;
        public Tournament Tournament { get; set; } = null!;

        public async Task<IActionResult> OnGetAsync(int id)
        {
            var match = await _context.Matches
                .Include(m => m.Player1!).ThenInclude(p => p.Members).ThenInclude(mem => mem.Athlete)
                .Include(m => m.Player2!).ThenInclude(p => p.Members).ThenInclude(mem => mem.Athlete)
                .Include(m => m.Tournament)
                .Include(m => m.Stage)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (match == null) return NotFound();

            Match = match;
            Tournament = match.Tournament;

            return Page();
        }
    }
}

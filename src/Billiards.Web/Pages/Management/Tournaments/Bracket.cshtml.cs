using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Billiards.Web.Pages.Management.Tournaments
{
    public class BracketModel : PageModel
    {
        private readonly AppDbContext _context;

        public BracketModel(AppDbContext context)
        {
            _context = context;
        }

        public Tournament Tournament { get; set; } = null!;
        public TournamentStage Stage { get; set; } = null!;
        public IList<Match> Matches { get; set; } = new List<Match>();

        public async Task<IActionResult> OnGetAsync(int id, int? stageId)
        {
            var tournament = await _context.Tournaments.FindAsync(id);
            if (tournament == null) return NotFound();
            
            TournamentStage? stage;
            if (stageId.HasValue && stageId > 0)
            {
                stage = await _context.TournamentStages.SingleOrDefaultAsync(item =>
                    item.Id == stageId.Value && item.TournamentId == id);
            }
            else
            {
                stage = await _context.TournamentStages
                    .Where(s => s.TournamentId == id && (s.Type == StageType.SingleElimination || s.Type == StageType.DoubleElimination))
                    .OrderBy(s => s.Sequence)
                    .FirstOrDefaultAsync();
            }

            if (stage == null || stage.TournamentId != id)
            {
                TempData["ErrorMessage"] = "Không tìm thấy nhánh đấu (Bracket). Vui lòng tạo Vòng đấu (loại Loại trực tiếp) trước.";
                return RedirectToPage("Stages", new { id });
            }

            Tournament = tournament;
            Stage = stage;

            Matches = await _context.Matches
                .Include(m => m.Player1!).ThenInclude(p => p.Members).ThenInclude(mem => mem.Athlete)
                .Include(m => m.Player2!).ThenInclude(p => p.Members).ThenInclude(mem => mem.Athlete)
                .Include(m => m.Winner!).ThenInclude(p => p.Members).ThenInclude(mem => mem.Athlete)
                .Where(m => m.StageId == stage.Id)
                .OrderBy(m => m.BracketNode)
                .ToListAsync();

            return Page();
        }
    }
}

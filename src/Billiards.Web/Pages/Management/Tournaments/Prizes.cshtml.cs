using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace Billiards.Web.Pages.Management.Tournaments
{
    public class PrizesModel : PageModel
    {
        private readonly AppDbContext _context;

        public PrizesModel(AppDbContext context)
        {
            _context = context;
        }

        public Tournament Tournament { get; set; } = null!;
        public List<TournamentPrize> Prizes { get; set; } = new();

        [BindProperty]
        public InputModel Input { get; set; } = new();

        public class InputModel
        {
            [Required]
            public string Title { get; set; } = string.Empty;
            
            [Required]
            public decimal Amount { get; set; }
            
            public string Currency { get; set; } = "VND";
            
            public string? Description { get; set; }
        }

        public async Task<IActionResult> OnGetAsync(int id)
        {
            var tournament = await _context.Tournaments
                .Include(t => t.Prizes)
                .FirstOrDefaultAsync(t => t.Id == id);

            if (tournament == null) return NotFound();

            Tournament = tournament;
            Prizes = tournament.Prizes.ToList();

            return Page();
        }

        public async Task<IActionResult> OnPostAddPrizeAsync(int id)
        {
            var tournament = await _context.Tournaments.FindAsync(id);
            if (tournament == null) return NotFound();

            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = "Vui lòng nhập đầy đủ thông tin giải thưởng.";
                return RedirectToPage(new { id });
            }

            var prize = new TournamentPrize
            {
                TournamentId = id,
                Title = Input.Title,
                Amount = Input.Amount,
                Currency = Input.Currency,
                Description = Input.Description
            };

            _context.TournamentPrizes.Add(prize);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Thêm giải thưởng thành công.";
            return RedirectToPage(new { id });
        }

        public async Task<IActionResult> OnPostRemovePrizeAsync(int id, int prizeId)
        {
            var prize = await _context.TournamentPrizes.FindAsync(prizeId);
            if (prize != null && prize.TournamentId == id)
            {
                _context.TournamentPrizes.Remove(prize);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Đã xóa giải thưởng.";
            }

            return RedirectToPage(new { id });
        }
    }
}

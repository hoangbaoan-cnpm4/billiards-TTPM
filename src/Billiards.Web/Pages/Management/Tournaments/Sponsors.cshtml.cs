using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace Billiards.Web.Pages.Management.Tournaments
{
    public class SponsorsModel : PageModel
    {
        private readonly AppDbContext _context;

        public SponsorsModel(AppDbContext context)
        {
            _context = context;
        }

        public Tournament Tournament { get; set; } = null!;
        public List<TournamentSponsor> Sponsors { get; set; } = new();

        [BindProperty]
        public InputModel Input { get; set; } = new();

        public class InputModel
        {
            [Required]
            public string Name { get; set; } = string.Empty;
            
            [Required]
            public SponsorTier Tier { get; set; }
            
            public string? LogoUrl { get; set; }
            
            public string? WebsiteUrl { get; set; }
        }

        public async Task<IActionResult> OnGetAsync(int id)
        {
            var tournament = await _context.Tournaments
                .Include(t => t.Sponsors)
                .FirstOrDefaultAsync(t => t.Id == id);

            if (tournament == null) return NotFound();

            Tournament = tournament;
            Sponsors = tournament.Sponsors.OrderBy(s => s.Tier).ToList();

            return Page();
        }

        public async Task<IActionResult> OnPostAddSponsorAsync(int id)
        {
            var tournament = await _context.Tournaments.FindAsync(id);
            if (tournament == null) return NotFound();

            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = "Vui lòng nhập đầy đủ thông tin nhà tài trợ.";
                return RedirectToPage(new { id });
            }

            var sponsor = new TournamentSponsor
            {
                TournamentId = id,
                Name = Input.Name,
                Tier = Input.Tier,
                LogoUrl = Input.LogoUrl,
                WebsiteUrl = Input.WebsiteUrl
            };

            _context.TournamentSponsors.Add(sponsor);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Thêm nhà tài trợ thành công.";
            return RedirectToPage(new { id });
        }

        public async Task<IActionResult> OnPostRemoveSponsorAsync(int id, int sponsorId)
        {
            var sponsor = await _context.TournamentSponsors.FindAsync(sponsorId);
            if (sponsor != null && sponsor.TournamentId == id)
            {
                _context.TournamentSponsors.Remove(sponsor);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Đã xóa nhà tài trợ.";
            }

            return RedirectToPage(new { id });
        }
    }
}

using System.ComponentModel.DataAnnotations;
using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Billiards.Web.Pages.Management.Tournaments
{
    public class EditModel : PageModel
    {
        private readonly AppDbContext _context;

        public EditModel(AppDbContext context)
        {
            _context = context;
        }

        [BindProperty]
        public InputModel Input { get; set; } = new();

        public Tournament Tournament { get; set; } = null!;

        public class InputModel
        {
            public int Id { get; set; }
            
            [Required(ErrorMessage = "Tên giải là bắt buộc")]
            public string Name { get; set; } = string.Empty;

            [Required(ErrorMessage = "Đường dẫn Slug là bắt buộc")]
            [RegularExpression(@"^[a-z0-9-]+$", ErrorMessage = "Slug chỉ chứa chữ thường, số và dấu gạch ngang")]
            public string Slug { get; set; } = string.Empty;

            [Required]
            public PoolGameType GameType { get; set; }

            [Required]
            public TournamentFormat Format { get; set; }

            public string? ShortDescription { get; set; }

            public string? RulesContent { get; set; }

            [Required]
            public DateTime RegistrationOpenAtUtc { get; set; }

            [Required]
            public DateTime RegistrationCloseAtUtc { get; set; }
            
            public DateTime? ExpectedStartDate { get; set; }
            public DateTime? ExpectedEndDate { get; set; }

            public int? MaxParticipants { get; set; }
            public bool IsRated { get; set; }
            public int NumberOfTiers { get; set; }
            
            public TournamentStatus Status { get; set; }
        }

        public async Task<IActionResult> OnGetAsync(int id)
        {
            var tournament = await _context.Tournaments.FindAsync(id);
            if (tournament == null) return NotFound();

            Tournament = tournament;
            
            Input = new InputModel
            {
                Id = tournament.Id,
                Name = tournament.Name,
                Slug = tournament.Slug,
                GameType = tournament.GameType,
                Format = tournament.Format,
                ShortDescription = tournament.ShortDescription,
                RulesContent = tournament.RulesContent,
                RegistrationOpenAtUtc = tournament.RegistrationOpenAtUtc.ToLocalTime(),
                RegistrationCloseAtUtc = tournament.RegistrationCloseAtUtc.ToLocalTime(),
                ExpectedStartDate = tournament.ExpectedStartDate?.ToLocalTime(),
                ExpectedEndDate = tournament.ExpectedEndDate?.ToLocalTime(),
                MaxParticipants = tournament.MaxParticipants,
                IsRated = tournament.IsRated,
                NumberOfTiers = tournament.NumberOfTiers,
                Status = tournament.Status
            };

            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            if (!ModelState.IsValid)
            {
                Tournament = await _context.Tournaments.FindAsync(Input.Id) ?? new Tournament();
                return Page();
            }

            var tournament = await _context.Tournaments.FindAsync(Input.Id);
            if (tournament == null) return NotFound();

            if (_context.Tournaments.Any(t => t.Slug == Input.Slug && t.Id != Input.Id))
            {
                ModelState.AddModelError("Input.Slug", "Slug này đã tồn tại ở giải đấu khác.");
                Tournament = tournament;
                return Page();
            }

            tournament.Name = Input.Name;
            tournament.Slug = Input.Slug;
            tournament.GameType = Input.GameType;
            tournament.Format = Input.Format;
            tournament.ShortDescription = Input.ShortDescription;
            tournament.RulesContent = Input.RulesContent;
            tournament.RegistrationOpenAtUtc = Input.RegistrationOpenAtUtc.ToUniversalTime();
            tournament.RegistrationCloseAtUtc = Input.RegistrationCloseAtUtc.ToUniversalTime();
            tournament.ExpectedStartDate = Input.ExpectedStartDate?.ToUniversalTime();
            tournament.ExpectedEndDate = Input.ExpectedEndDate?.ToUniversalTime();
            tournament.MaxParticipants = Input.MaxParticipants;
            tournament.IsRated = Input.IsRated;
            // Only allow changing tiers if no tier configuration has been heavily done, but for now we just update it.
            tournament.NumberOfTiers = Input.NumberOfTiers;
            tournament.Status = Input.Status;

            await _context.SaveChangesAsync();

            return RedirectToPage("./Details", new { id = tournament.Id });
        }
    }
}

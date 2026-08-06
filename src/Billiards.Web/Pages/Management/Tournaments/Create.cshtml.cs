using System.ComponentModel.DataAnnotations;
using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Billiards.Web.Pages.Management.Tournaments
{
    public class CreateModel : PageModel
    {
        private readonly AppDbContext _context;

        public CreateModel(AppDbContext context)
        {
            _context = context;
        }

        [BindProperty]
        public InputModel Input { get; set; } = new();

        public class InputModel
        {
            [Required(ErrorMessage = "Tên giải là bắt buộc")]
            public string Name { get; set; } = string.Empty;

            [Required(ErrorMessage = "Đường dẫn Slug là bắt buộc")]
            [RegularExpression(@"^[a-z0-9-]+$", ErrorMessage = "Slug chỉ chứa chữ thường, số và dấu gạch ngang")]
            public string Slug { get; set; } = string.Empty;

            [Required]
            public PoolGameType GameType { get; set; } = PoolGameType.Pool9;

            [Required]
            public TournamentFormat Format { get; set; } = TournamentFormat.Singles;

            public string? ShortDescription { get; set; }

            public string? RulesContent { get; set; }

            [Required]
            public DateTime RegistrationOpenAtUtc { get; set; } = DateTime.UtcNow;

            [Required]
            public DateTime RegistrationCloseAtUtc { get; set; } = DateTime.UtcNow.AddDays(7);
            
            public DateTime? ExpectedStartDate { get; set; }
            public DateTime? ExpectedEndDate { get; set; }

            public int? MaxParticipants { get; set; }

            public bool IsRated { get; set; } = true;

            [Range(1, 10)]
            public int NumberOfTiers { get; set; } = 4;
        }

        public IActionResult OnGet()
        {
            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            if (!ModelState.IsValid)
            {
                return Page();
            }

            if (_context.Tournaments.Any(t => t.Slug == Input.Slug))
            {
                ModelState.AddModelError("Input.Slug", "Slug này đã tồn tại.");
                return Page();
            }

            var tournament = new Tournament
            {
                Name = Input.Name,
                Slug = Input.Slug,
                GameType = Input.GameType,
                Format = Input.Format,
                ShortDescription = Input.ShortDescription,
                RulesContent = Input.RulesContent,
                RegistrationOpenAtUtc = Input.RegistrationOpenAtUtc.ToUniversalTime(),
                RegistrationCloseAtUtc = Input.RegistrationCloseAtUtc.ToUniversalTime(),
                ExpectedStartDate = Input.ExpectedStartDate?.ToUniversalTime(),
                ExpectedEndDate = Input.ExpectedEndDate?.ToUniversalTime(),
                MaxParticipants = Input.MaxParticipants,
                IsRated = Input.IsRated,
                NumberOfTiers = Input.NumberOfTiers,
                Status = TournamentStatus.Draft
            };

            _context.Tournaments.Add(tournament);
            await _context.SaveChangesAsync();

            return RedirectToPage("./Index");
        }
    }
}

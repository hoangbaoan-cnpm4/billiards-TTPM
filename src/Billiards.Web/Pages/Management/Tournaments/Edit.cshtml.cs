using System.ComponentModel.DataAnnotations;
using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Billiards.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Billiards.Web.Pages.Management.Tournaments
{
    public class EditModel : PageModel
    {
        private readonly AppDbContext _context;
        private readonly TournamentTimeZone _tournamentTimeZone;

        public EditModel(AppDbContext context, TournamentTimeZone tournamentTimeZone)
        {
            _context = context;
            _tournamentTimeZone = tournamentTimeZone;
        }

        [BindProperty]
        public InputModel Input { get; set; } = new();

        public Tournament Tournament { get; set; } = null!;

        public class InputModel : IValidatableObject
        {
            [Range(1, int.MaxValue)]
            public int Id { get; set; }
            
            [Required(ErrorMessage = "Tên giải là bắt buộc")]
            [StringLength(200, MinimumLength = 3)]
            public string Name { get; set; } = string.Empty;

            [Required(ErrorMessage = "Đường dẫn Slug là bắt buộc")]
            [RegularExpression(@"^[a-z0-9-]+$", ErrorMessage = "Slug chỉ chứa chữ thường, số và dấu gạch ngang")]
            [StringLength(100, MinimumLength = 3)]
            public string Slug { get; set; } = string.Empty;

            [Required]
            [EnumDataType(typeof(PoolGameType))]
            public PoolGameType GameType { get; set; }

            [Required]
            [EnumDataType(typeof(TournamentFormat))]
            public TournamentFormat Format { get; set; }

            [StringLength(1000)]
            public string? ShortDescription { get; set; }

            [StringLength(50000)]
            public string? RulesContent { get; set; }

            [Required]
            public DateTime RegistrationOpenAtUtc { get; set; }

            [Required]
            public DateTime RegistrationCloseAtUtc { get; set; }
            
            public DateTime? ExpectedStartDate { get; set; }
            public DateTime? ExpectedEndDate { get; set; }

            [Range(2, 4096)]
            public int? MaxParticipants { get; set; }
            public bool IsRated { get; set; }
            [Range(1, 10)]
            public int NumberOfTiers { get; set; }
            
            [EnumDataType(typeof(TournamentStatus))]
            public TournamentStatus Status { get; set; }

            public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
            {
                if (RegistrationCloseAtUtc <= RegistrationOpenAtUtc)
                    yield return new ValidationResult("Thời gian đóng đăng ký phải sau thời gian mở đăng ký.", [nameof(RegistrationCloseAtUtc)]);
                if (ExpectedStartDate.HasValue && ExpectedStartDate.Value.Date < RegistrationCloseAtUtc.Date)
                    yield return new ValidationResult("Ngày bắt đầu dự kiến không được trước ngày đóng đăng ký.", [nameof(ExpectedStartDate)]);
                if (ExpectedEndDate.HasValue && ExpectedStartDate.HasValue && ExpectedEndDate.Value.Date < ExpectedStartDate.Value.Date)
                    yield return new ValidationResult("Ngày kết thúc dự kiến không được trước ngày bắt đầu.", [nameof(ExpectedEndDate)]);
            }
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
                RegistrationOpenAtUtc = _tournamentTimeZone.ToLocal(tournament.RegistrationOpenAtUtc),
                RegistrationCloseAtUtc = _tournamentTimeZone.ToLocal(tournament.RegistrationCloseAtUtc),
                ExpectedStartDate = ToLocalDate(tournament.ExpectedStartDate),
                ExpectedEndDate = ToLocalDate(tournament.ExpectedEndDate),
                MaxParticipants = tournament.MaxParticipants,
                IsRated = tournament.IsRated,
                NumberOfTiers = tournament.NumberOfTiers,
                Status = tournament.Status
            };

            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            ValidateProductionFormat();
            if (!ModelState.IsValid)
            {
                Tournament = await _context.Tournaments.FindAsync(Input.Id) ?? new Tournament();
                return Page();
            }

            var tournament = await _context.Tournaments.FindAsync(Input.Id);
            if (tournament == null) return NotFound();

            if (tournament.Format != Input.Format)
            {
                var hasOperationalData = await _context.RegistrationRequests.AnyAsync(request => request.TournamentId == Input.Id) ||
                                         await _context.TournamentEntrants.AnyAsync(entrant => entrant.TournamentId == Input.Id) ||
                                         await _context.Matches.AnyAsync(match => match.TournamentId == Input.Id);
                if (hasOperationalData)
                {
                    ModelState.AddModelError("Input.Format", "Không thể đổi thể thức sau khi giải đã có đăng ký, entrant hoặc trận đấu.");
                    Tournament = tournament;
                    return Page();
                }
            }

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
            tournament.RegistrationOpenAtUtc = _tournamentTimeZone.ToUtc(Input.RegistrationOpenAtUtc);
            tournament.RegistrationCloseAtUtc = _tournamentTimeZone.ToUtc(Input.RegistrationCloseAtUtc);
            tournament.ExpectedStartDate = ToStoredDate(Input.ExpectedStartDate);
            tournament.ExpectedEndDate = ToStoredDate(Input.ExpectedEndDate);
            tournament.MaxParticipants = Input.MaxParticipants;
            tournament.IsRated = Input.IsRated;
            // Only allow changing tiers if no tier configuration has been heavily done, but for now we just update it.
            tournament.NumberOfTiers = Input.NumberOfTiers;
            tournament.Status = Input.Status;

            await _context.SaveChangesAsync();

            return RedirectToPage("./Details", new { id = tournament.Id });
        }

        private DateTime? ToLocalDate(DateTime? value) =>
            value.HasValue ? _tournamentTimeZone.ToLocal(value.Value).Date : null;

        private static DateTime? ToStoredDate(DateTime? value) =>
            value.HasValue ? DateTime.SpecifyKind(value.Value.Date, DateTimeKind.Utc) : null;

        private void ValidateProductionFormat()
        {
            if (Input.Format is not (TournamentFormat.Singles or TournamentFormat.Doubles))
            {
                ModelState.AddModelError("Input.Format", "Production V1 chỉ hỗ trợ Singles và Doubles.");
            }

            if (Input.Format == TournamentFormat.Doubles && Input.IsRated)
            {
                ModelState.AddModelError("Input.IsRated", "Giải Doubles bắt buộc không tính Global Rating.");
            }
        }
    }
}

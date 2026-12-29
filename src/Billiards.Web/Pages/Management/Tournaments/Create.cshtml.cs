using System.ComponentModel.DataAnnotations;
using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Billiards.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Billiards.Web.Pages.Management.Tournaments
{
    public class CreateModel : PageModel
    {
        private readonly AppDbContext _context;
        private readonly TournamentTimeZone _tournamentTimeZone;

        public CreateModel(AppDbContext context, TournamentTimeZone tournamentTimeZone)
        {
            _context = context;
            _tournamentTimeZone = tournamentTimeZone;
        }

        [BindProperty]
        public InputModel Input { get; set; } = new();

        public class InputModel : IValidatableObject
        {
            [Required(ErrorMessage = "Tên giải là bắt buộc")]
            [StringLength(200, MinimumLength = 3)]
            public string Name { get; set; } = string.Empty;

            [Required(ErrorMessage = "Đường dẫn Slug là bắt buộc")]
            [RegularExpression(@"^[a-z0-9-]+$", ErrorMessage = "Slug chỉ chứa chữ thường, số và dấu gạch ngang")]
            [StringLength(100, MinimumLength = 3)]
            public string Slug { get; set; } = string.Empty;

            [Required]
            [EnumDataType(typeof(PoolGameType))]
            public PoolGameType GameType { get; set; } = PoolGameType.Pool9;

            [Required]
            [EnumDataType(typeof(TournamentFormat))]
            public TournamentFormat Format { get; set; } = TournamentFormat.Singles;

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

            public bool IsRated { get; set; } = true;

            [Range(1, 10)]
            public int NumberOfTiers { get; set; } = 4;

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

        public IActionResult OnGet()
        {
            var nowLocal = _tournamentTimeZone.ToLocal(DateTime.UtcNow);
            Input.RegistrationOpenAtUtc = nowLocal;
            Input.RegistrationCloseAtUtc = nowLocal.AddDays(7);
            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            ValidateProductionFormat();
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
                RegistrationOpenAtUtc = _tournamentTimeZone.ToUtc(Input.RegistrationOpenAtUtc),
                RegistrationCloseAtUtc = _tournamentTimeZone.ToUtc(Input.RegistrationCloseAtUtc),
                ExpectedStartDate = ToStoredDate(Input.ExpectedStartDate),
                ExpectedEndDate = ToStoredDate(Input.ExpectedEndDate),
                MaxParticipants = Input.MaxParticipants,
                IsRated = Input.IsRated,
                NumberOfTiers = Input.NumberOfTiers,
                Status = TournamentStatus.Draft
            };

            _context.Tournaments.Add(tournament);
            await _context.SaveChangesAsync();

            return RedirectToPage("./Index");
        }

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

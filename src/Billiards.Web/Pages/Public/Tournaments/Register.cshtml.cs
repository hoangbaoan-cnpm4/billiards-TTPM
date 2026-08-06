using System.ComponentModel.DataAnnotations;
using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Billiards.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Billiards.Web.Pages.Public.Tournaments
{
    public class RegisterModel : PageModel
    {
        private readonly AppDbContext _context;
        private readonly INameNormalizationService _nameNormalization;

        public RegisterModel(AppDbContext context, INameNormalizationService nameNormalization)
        {
            _context = context;
            _nameNormalization = nameNormalization;
        }

        public Tournament Tournament { get; set; } = null!;

        [BindProperty]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Tên phải từ 2 đến 100 ký tự")]
        public string? PlayerName { get; set; }

        [BindProperty]
        public Guid? ExistingAthleteId { get; set; }

        [BindProperty]
        public bool ChangeName { get; set; }

        public List<Athlete> AvailableAthletes { get; set; } = new();

        public bool IsSuccess { get; set; }

        public async Task<IActionResult> OnGetAsync(string slug)
        {
            var tournament = await _context.Tournaments
                .FirstOrDefaultAsync(t => t.Slug == slug);

            if (tournament == null) return NotFound();

            Tournament = tournament;

            if (Tournament.Status != TournamentStatus.RegistrationOpen)
            {
                return Page(); // View will handle showing closed message
            }

            AvailableAthletes = await _context.Athletes
                .OrderBy(a => a.DisplayName)
                .ToListAsync();

            return Page();
        }

        public async Task<IActionResult> OnPostAsync(string slug)
        {
            var tournament = await _context.Tournaments
                .FirstOrDefaultAsync(t => t.Slug == slug);

            if (tournament == null) return NotFound();

            Tournament = tournament;

            if (Tournament.Status != TournamentStatus.RegistrationOpen)
            {
                ModelState.AddModelError("", "Giải đấu không ở trạng thái mở đăng ký.");
                return Page();
            }

            AvailableAthletes = await _context.Athletes.OrderBy(a => a.DisplayName).ToListAsync();

            if (ExistingAthleteId.HasValue && !ChangeName)
            {
                var existing = await _context.Athletes.FindAsync(ExistingAthleteId.Value);
                if (existing != null)
                {
                    PlayerName = existing.DisplayName;
                    ModelState.Remove("PlayerName");
                }
            }

            if (string.IsNullOrWhiteSpace(PlayerName))
            {
                ModelState.AddModelError("PlayerName", "Vui lòng nhập họ tên.");
            }

            if (!ModelState.IsValid)
            {
                return Page();
            }

            // Normalization
            var normalizedInput = _nameNormalization.NormalizeName(PlayerName);
            var searchInput = _nameNormalization.CreateSearchName(normalizedInput);

            // Check existing request
            var existingRequest = await _context.RegistrationRequests
                .Where(r => r.TournamentId == Tournament.Id && 
                           (r.Status == RegistrationRequestStatus.Pending || r.Status == RegistrationRequestStatus.Approved))
                .ToListAsync();

            if (existingRequest.Any(r => _nameNormalization.NormalizeName(r.PlayerName) == normalizedInput))
            {
                ModelState.AddModelError("PlayerName", "Tên này đã được đăng ký hoặc đang chờ duyệt.");
                return Page();
            }

            var request = new RegistrationRequest
            {
                TournamentId = Tournament.Id,
                PlayerName = PlayerName.Trim(),
                ExistingAthleteId = ExistingAthleteId,
                Status = RegistrationRequestStatus.Pending,
                CreatedAtUtc = DateTime.UtcNow
            };

            _context.RegistrationRequests.Add(request);
            await _context.SaveChangesAsync();

            IsSuccess = true;
            return Page();
        }
    }
}

using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Billiards.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace Billiards.Web.Pages.Management.Tournaments
{
    public class RegistrationsModel : PageModel
    {
        private readonly AppDbContext _context;
        private readonly INameNormalizationService _nameNormalization;
        private readonly IAuditLogService _auditLogService;
        private readonly ITournamentDrawService _drawService;

        public RegistrationsModel(AppDbContext context, INameNormalizationService nameNormalization, IAuditLogService auditLogService, ITournamentDrawService drawService)
        {
            _context = context;
            _nameNormalization = nameNormalization;
            _auditLogService = auditLogService;
            _drawService = drawService;
        }

        public Tournament Tournament { get; set; } = null!;
        public List<RegistrationRequest> PendingRequests { get; set; } = new();
        public List<RegistrationRequest> ProcessedRequests { get; set; } = new();

        public async Task<IActionResult> OnGetAsync(int id)
        {
            var tournament = await _context.Tournaments.FindAsync(id);
            if (tournament == null) return NotFound();

            Tournament = tournament;

            var requests = await _context.RegistrationRequests
                .Include(r => r.ExistingAthlete)
                .Where(r => r.TournamentId == id)
                .OrderBy(r => r.CreatedAtUtc)
                .ToListAsync();

            PendingRequests = requests.Where(r => r.Status == RegistrationRequestStatus.Pending).ToList();
            ProcessedRequests = requests.Where(r => r.Status != RegistrationRequestStatus.Pending).ToList();

            return Page();
        }

        public async Task<IActionResult> OnPostApproveAsync(int id, long requestId)
        {
            var request = await _context.RegistrationRequests
                .Include(r => r.Tournament)
                .Include(r => r.ExistingAthlete)
                .FirstOrDefaultAsync(r => r.Id == requestId && r.TournamentId == id);

            if (request == null || request.Status != RegistrationRequestStatus.Pending) return BadRequest();

            // Validate Max Participants
            if (request.Tournament.MaxParticipants.HasValue)
            {
                int currentApproved = await _context.RegistrationRequests
                    .CountAsync(r => r.TournamentId == id && r.Status == RegistrationRequestStatus.Approved);
                
                if (currentApproved >= request.Tournament.MaxParticipants.Value)
                {
                    TempData["ErrorMessage"] = $"Không thể duyệt! Giải đấu đã đạt giới hạn {request.Tournament.MaxParticipants.Value} người tham gia.";
                    return RedirectToPage(new { id = id });
                }
            }

            Athlete athlete;
            if (request.ExistingAthleteId.HasValue)
            {
                athlete = await _context.Athletes.FindAsync(request.ExistingAthleteId.Value);
                if (athlete == null) return BadRequest("Athlete not found");

                // Check for name change
                if (athlete.DisplayName != request.PlayerName)
                {
                    athlete.DisplayName = request.PlayerName;
                    athlete.NormalizedName = _nameNormalization.NormalizeName(request.PlayerName);
                    athlete.SearchName = _nameNormalization.CreateSearchName(athlete.NormalizedName);
                    
                    await _auditLogService.LogAsync("UPDATE_ATHLETE_NAME", "Athlete", athlete.Id.ToString(), $"Tên cập nhật qua Đăng ký giải {request.Tournament.Name}. Tên cũ: {athlete.DisplayName}");
                }
            }
            else
            {
                // Create new athlete
                var normalized = _nameNormalization.NormalizeName(request.PlayerName);
                var search = _nameNormalization.CreateSearchName(normalized);
                
                athlete = new Athlete
                {
                    DisplayName = request.PlayerName,
                    NormalizedName = normalized,
                    SearchName = search,
                    InternalNameKey = Guid.NewGuid().ToString("N") // Simple key for now
                };
                _context.Athletes.Add(athlete);
            }

            request.ExistingAthleteId = athlete.Id;
            request.Status = RegistrationRequestStatus.Approved;
            request.ReviewedByUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            request.ReviewedAtUtc = DateTime.UtcNow;

            // In full implementation, we'd add TournamentEntrant here.
            // For now, Sprint 2 focuses on registration requests.

            await _context.SaveChangesAsync();
            return RedirectToPage(new { id = id });
        }

        public async Task<IActionResult> OnPostRejectAsync(int id, long requestId)
        {
            var request = await _context.RegistrationRequests
                .FirstOrDefaultAsync(r => r.Id == requestId && r.TournamentId == id);

            if (request == null || request.Status != RegistrationRequestStatus.Pending) return BadRequest();

            request.Status = RegistrationRequestStatus.Rejected;
            request.ReviewedByUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            request.ReviewedAtUtc = DateTime.UtcNow;

            await _context.SaveChangesAsync();
            return RedirectToPage(new { id = id });
        }

        public async Task<IActionResult> OnPostUndoAsync(int id, long requestId)
        {
            var request = await _context.RegistrationRequests
                .FirstOrDefaultAsync(r => r.Id == requestId && r.TournamentId == id);

            if (request == null) return BadRequest();

            request.Status = RegistrationRequestStatus.Pending;
            request.ReviewedByUserId = null;
            request.ReviewedAtUtc = null;

            await _context.SaveChangesAsync();
            return RedirectToPage(new { id = id });
        }

        public async Task<IActionResult> OnPostPairRandomDoublesAsync(int id)
        {
            var tournament = await _context.Tournaments.FindAsync(id);
            if (tournament == null || tournament.Format != TournamentFormat.Doubles)
            {
                return BadRequest("Giải đấu không hỗ trợ ghép đôi hoặc không tồn tại.");
            }

            try
            {
                await _drawService.PairRandomDoublesAsync(id);
                TempData["SuccessMessage"] = "Đã thực hiện ghép đôi ngẫu nhiên thành công.";
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = $"Lỗi ghép đôi: {ex.Message}";
            }

            return RedirectToPage(new { id });
        }
    }
}

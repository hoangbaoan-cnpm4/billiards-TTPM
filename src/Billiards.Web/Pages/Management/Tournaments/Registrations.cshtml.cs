using System.Security.Claims;
using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Billiards.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Billiards.Web.Pages.Management.Tournaments;

public class RegistrationsModel : PageModel
{
    private readonly AppDbContext _context;
    private readonly ITournamentDrawService _drawService;
    private readonly IRegistrationService _registrationService;

    public RegistrationsModel(
        AppDbContext context,
        ITournamentDrawService drawService,
        IRegistrationService registrationService)
    {
        _context = context;
        _drawService = drawService;
        _registrationService = registrationService;
    }

    public Tournament Tournament { get; set; } = null!;
    public List<RegistrationRequest> PendingRequests { get; set; } = new();
    public List<RegistrationRequest> ProcessedRequests { get; set; } = new();

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var tournament = await _context.Tournaments.FindAsync(id);
        if (tournament is null) return NotFound();

        Tournament = tournament;
        var requests = await _context.RegistrationRequests
            .Include(request => request.ExistingAthlete)
            .Include(request => request.Athlete)
            .Include(request => request.Entrant)
            .Where(request => request.TournamentId == id)
            .OrderBy(request => request.CreatedAtUtc)
            .ToListAsync();

        PendingRequests = requests
            .Where(request => request.Status == RegistrationRequestStatus.Pending)
            .ToList();
        ProcessedRequests = requests
            .Where(request => request.Status != RegistrationRequestStatus.Pending)
            .ToList();
        return Page();
    }

    public async Task<IActionResult> OnPostApproveAsync(int id, long requestId)
    {
        var result = await _registrationService.ApproveAsync(
            id,
            requestId,
            User.FindFirstValue(ClaimTypes.NameIdentifier));

        TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Success
            ? "Đã duyệt đăng ký và tạo entrant thành công."
            : result.ErrorMessage;
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostRejectAsync(int id, long requestId)
    {
        var request = await _context.RegistrationRequests
            .SingleOrDefaultAsync(item => item.Id == requestId && item.TournamentId == id);
        if (request is null || request.Status != RegistrationRequestStatus.Pending)
        {
            return BadRequest();
        }

        request.Status = RegistrationRequestStatus.Rejected;
        request.AthleteId = null;
        request.EntrantId = null;
        request.ReviewedByUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        request.ReviewedAtUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostUndoAsync(int id, long requestId)
    {
        var result = await _registrationService.UndoApprovalAsync(
            id,
            requestId,
            User.FindFirstValue(ClaimTypes.NameIdentifier));

        TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Success
            ? "Đã hoàn tác duyệt đăng ký và xóa entrant tương ứng."
            : result.ErrorMessage;
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostPairRandomDoublesAsync(int id)
    {
        var tournament = await _context.Tournaments.FindAsync(id);
        if (tournament is null || tournament.Format != TournamentFormat.Doubles)
        {
            return BadRequest("Giải đấu không tồn tại hoặc không phải thể thức đôi.");
        }

        try
        {
            await _drawService.PairRandomDoublesAsync(id);
            TempData["SuccessMessage"] = "Đã ghép đôi ngẫu nhiên thành công.";
        }
        catch (Exception exception)
        {
            TempData["ErrorMessage"] = $"Lỗi ghép đôi: {exception.Message}";
        }

        return RedirectToPage(new { id });
    }
}

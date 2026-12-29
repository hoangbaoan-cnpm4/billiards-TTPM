using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Billiards.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Billiards.Web.Pages.Management.Tournaments;

public class TiersModel : PageModel
{
    private readonly AppDbContext _context;
    private readonly ITieringService _tieringService;

    public TiersModel(AppDbContext context, ITieringService tieringService)
    {
        _context = context;
        _tieringService = tieringService;
    }

    public Tournament Tournament { get; set; } = null!;
    public IList<TournamentEntrant> Entrants { get; set; } = new List<TournamentEntrant>();

    [BindProperty]
    public Dictionary<int, int> FinalTiers { get; set; } = new();

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var tournament = await _context.Tournaments.FindAsync(id);
        if (tournament is null) return NotFound();

        Tournament = tournament;
        Entrants = await _context.TournamentEntrants
            .Include(entrant => entrant.Members)
                .ThenInclude(member => member.Athlete)
            .Where(entrant => entrant.TournamentId == id)
            .OrderBy(entrant => entrant.FinalTier ?? 999)
            .ThenByDescending(entrant => entrant.RatingSnapshot)
            .ToListAsync();

        foreach (var entrant in Entrants)
        {
            FinalTiers[entrant.Id] = entrant.FinalTier ?? entrant.ProposedTier ?? 0;
        }

        return Page();
    }

    public async Task<IActionResult> OnPostSnapshotAsync(int id)
    {
        if (!await _context.Tournaments.AnyAsync(tournament => tournament.Id == id))
        {
            return NotFound();
        }

        var approvedRequests = await _context.RegistrationRequests
            .Include(request => request.Athlete)
            .Include(request => request.Entrant)
            .Where(request => request.TournamentId == id &&
                              request.Status == RegistrationRequestStatus.Approved)
            .ToListAsync();

        var invalidCount = approvedRequests.Count(request =>
            request.Athlete is null ||
            request.Entrant is null ||
            request.Entrant.TournamentId != id);
        if (invalidCount > 0)
        {
            TempData["ErrorMessage"] = $"Có {invalidCount} đăng ký đã duyệt thiếu liên kết Athlete/Entrant hợp lệ.";
            return RedirectToPage(new { id });
        }

        foreach (var request in approvedRequests)
        {
            request.Entrant!.RatingSnapshot = request.Athlete!.GlobalRating;
            request.Entrant.RatedMatchCountSnapshot = request.Athlete.RatedMatchCount;
        }

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Đã cập nhật rating snapshot cho {approvedRequests.Count} đăng ký bằng liên kết ID.";
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostAutoDivideAsync(int id)
    {
        var tournament = await _context.Tournaments.FindAsync(id);
        if (tournament is null) return NotFound();

        var entrants = await _context.TournamentEntrants
            .Include(entrant => entrant.Members)
            .Where(entrant => entrant.TournamentId == id)
            .ToListAsync();

        _tieringService.DivideByQuantity(entrants, tournament.NumberOfTiers);
        await _context.SaveChangesAsync();
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostSaveOverridesAsync(int id)
    {
        var tournament = await _context.Tournaments.FindAsync(id);
        if (tournament is null) return NotFound();

        var entrants = await _context.TournamentEntrants
            .Where(entrant => entrant.TournamentId == id)
            .ToListAsync();

        var postedIds = FinalTiers.Keys.ToHashSet();
        if (postedIds.Except(entrants.Select(entrant => entrant.Id)).Any())
        {
            return BadRequest("Danh sách entrant chứa ID không thuộc giải đấu.");
        }

        if (FinalTiers.Values.Any(tier => tier < 1 || tier > tournament.NumberOfTiers))
        {
            return BadRequest("Hạng được gửi lên nằm ngoài phạm vi cấu hình của giải đấu.");
        }

        foreach (var entrant in entrants)
        {
            if (FinalTiers.TryGetValue(entrant.Id, out var newTier) &&
                newTier > 0 &&
                newTier <= tournament.NumberOfTiers &&
                newTier != entrant.FinalTier)
            {
                entrant.FinalTier = newTier;
            }
        }

        await _context.SaveChangesAsync();
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostRemoveEntrantAsync(int id, long entrantId)
    {
        var entrant = await _context.TournamentEntrants
            .SingleOrDefaultAsync(item => item.Id == entrantId && item.TournamentId == id);
        if (entrant is null) return NotFound();

        var hasMatches = await _context.Matches.AnyAsync(match =>
            match.TournamentId == id &&
            (match.Player1Id == entrant.Id || match.Player2Id == entrant.Id || match.WinnerId == entrant.Id));
        var hasGroups = await _context.GroupMembers.AnyAsync(member =>
            member.EntrantId == entrant.Id && member.Group.Stage.TournamentId == id);
        if (hasMatches || hasGroups)
        {
            TempData["ErrorMessage"] = "Không thể xóa entrant vì đã được sử dụng trong bảng hoặc trận đấu.";
            return RedirectToPage(new { id });
        }

        var linkedRequests = await _context.RegistrationRequests
            .Where(request => request.TournamentId == id && request.EntrantId == entrant.Id)
            .ToListAsync();
        foreach (var request in linkedRequests)
        {
            request.Status = RegistrationRequestStatus.Pending;
            request.AthleteId = null;
            request.EntrantId = null;
            request.ReviewedByUserId = null;
            request.ReviewedAtUtc = null;
        }

        _context.TournamentEntrants.Remove(entrant);
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Đã xóa entrant và đưa đăng ký liên quan về trạng thái chờ duyệt.";
        return RedirectToPage(new { id });
    }
}

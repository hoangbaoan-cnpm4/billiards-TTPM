using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Billiards.Web.Pages.Management.Tournaments
{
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
            if (tournament == null) return NotFound();

            Tournament = tournament;
            
            // Auto-cleanup: if any entrant points to a merged athlete, remove it or migrate it
            var mergedEntrantIds = await _context.TournamentEntrantMembers
                .Where(m => m.TournamentEntrant.TournamentId == id && m.Athlete.IsMerged)
                .Select(m => m.TournamentEntrantId)
                .ToListAsync();
            
            var mergedEntrants = await _context.TournamentEntrants
                .Where(e => mergedEntrantIds.Contains(e.Id))
                .ToListAsync();
            
            if (mergedEntrants.Any())
            {
                _context.TournamentEntrants.RemoveRange(mergedEntrants);
                await _context.SaveChangesAsync();
            }

            // Auto-cleanup 2: Remove ghost entrants that have no members (due to old schema)
            var ghostEntrants = await _context.TournamentEntrants
                .Include(e => e.Members)
                .Where(e => e.TournamentId == id && !e.Members.Any())
                .ToListAsync();
                
            if (ghostEntrants.Any())
            {
                var ghostIds = ghostEntrants.Select(e => e.Id).ToList();
                
                var matchesToDelete = await _context.Matches
                    .Where(m => (m.Player1Id.HasValue && ghostIds.Contains(m.Player1Id.Value)) || 
                                (m.Player2Id.HasValue && ghostIds.Contains(m.Player2Id.Value)) || 
                                (m.WinnerId.HasValue && ghostIds.Contains(m.WinnerId.Value)))
                    .ToListAsync();
                _context.Matches.RemoveRange(matchesToDelete);

                var gmToDelete = await _context.GroupMembers
                    .Where(gm => ghostIds.Contains(gm.EntrantId))
                    .ToListAsync();
                _context.GroupMembers.RemoveRange(gmToDelete);

                _context.TournamentEntrants.RemoveRange(ghostEntrants);
                await _context.SaveChangesAsync();
            }

            Entrants = await _context.TournamentEntrants
                .Include(e => e.Members).ThenInclude(m => m.Athlete)
                .Where(e => e.TournamentId == id)
                .OrderBy(e => e.FinalTier ?? 999)
                .ThenByDescending(e => e.RatingSnapshot)
                .ToListAsync();

            foreach (var entrant in Entrants)
            {
                FinalTiers[entrant.Id] = entrant.FinalTier ?? entrant.ProposedTier ?? 0;
            }

            return Page();
        }

        public async Task<IActionResult> OnPostSnapshotAsync(int id)
        {
            // Simplified logic: snapshot registered athletes
            var tournament = await _context.Tournaments.FindAsync(id);
            if (tournament == null) return NotFound();

            // Find athletes with approved registration that aren't entrants yet
            var approvedRequests = await _context.RegistrationRequests
                .Where(r => r.TournamentId == id && r.Status == Domain.Enums.RegistrationRequestStatus.Approved)
                .ToListAsync();

            // In a real scenario we link requests to Athletes. For this POC, let's just grab all Athletes 
            // since we created new Athletes on Approval.
            var athleteNames = approvedRequests.Select(r => r.PlayerName).ToList();
            var explicitAthleteIds = approvedRequests.Where(r => r.ExistingAthleteId.HasValue).Select(r => r.ExistingAthleteId.Value).ToList();
            
            var athletes = await _context.Athletes
                .Where(a => athleteNames.Contains(a.DisplayName) || explicitAthleteIds.Contains(a.Id))
                .ToListAsync();

            // Find all pending or rejected requests that have an associated athlete
            var unapprovedRequests = await _context.RegistrationRequests
                .Where(r => r.TournamentId == id && r.Status != Domain.Enums.RegistrationRequestStatus.Approved && r.ExistingAthleteId.HasValue)
                .ToListAsync();
            var unapprovedAthleteIds = unapprovedRequests.Select(r => r.ExistingAthleteId.Value).ToList();

            var existingEntrants = await _context.TournamentEntrants
                .Include(e => e.Members)
                .Where(e => e.TournamentId == id)
                .ToListAsync();

            // Remove entrants whose registration is no longer approved
            var entrantsToRemove = existingEntrants.Where(e => e.Members.Any(m => unapprovedAthleteIds.Contains(m.AthleteId))).ToList();
            
            if (entrantsToRemove.Any())
            {
                // Check if they are already in a match
                bool hasMatches = await _context.Matches.AnyAsync(m => m.Stage.TournamentId == id);
                if (hasMatches)
                {
                    TempData["ErrorMessage"] = "Không thể đồng bộ danh sách! Một số VĐV đã bị hủy duyệt nhưng sơ đồ thi đấu đã được tạo. Vui lòng xóa sơ đồ thi đấu trước.";
                    return RedirectToPage(new { id });
                }
                
                _context.TournamentEntrants.RemoveRange(entrantsToRemove);
                TempData["SuccessMessage"] = $"Đã đồng bộ: Đã xóa {entrantsToRemove.Count} VĐV do bị hủy duyệt đăng ký.";
            }

            foreach (var athlete in athletes)
            {
                // Resolve merged athlete
                var targetAthlete = athlete;
                while (targetAthlete.IsMerged && targetAthlete.MergedTargetId.HasValue)
                {
                    var next = await _context.Athletes.FindAsync(targetAthlete.MergedTargetId.Value);
                    if (next == null) break;
                    targetAthlete = next;
                }

                if (!existingEntrants.Any(e => e.Members.Any(m => m.AthleteId == targetAthlete.Id)) && !entrantsToRemove.Any(e => e.Members.Any(m => m.AthleteId == targetAthlete.Id)))
                {
                    var newEntrant = new TournamentEntrant
                    {
                        TournamentId = id,
                        RatingSnapshot = targetAthlete.GlobalRating,
                        RatedMatchCountSnapshot = targetAthlete.RatedMatchCount
                    };
                    newEntrant.Members.Add(new TournamentEntrantMember { AthleteId = targetAthlete.Id });
                    _context.TournamentEntrants.Add(newEntrant);
                }
            }

            await _context.SaveChangesAsync();
            return RedirectToPage(new { id });
        }

        public async Task<IActionResult> OnPostAutoDivideAsync(int id)
        {
            var tournament = await _context.Tournaments.FindAsync(id);
            if (tournament == null) return NotFound();

            var entrants = await _context.TournamentEntrants
                .Include(e => e.Members)
                .Where(e => e.TournamentId == id)
                .ToListAsync();

            _tieringService.DivideByQuantity(entrants, tournament.NumberOfTiers);

            await _context.SaveChangesAsync();
            return RedirectToPage(new { id });
        }

        public async Task<IActionResult> OnPostSaveOverridesAsync(int id)
        {
            var entrants = await _context.TournamentEntrants
                .Where(e => e.TournamentId == id)
                .ToListAsync();

            foreach (var entrant in entrants)
            {
                if (FinalTiers.TryGetValue(entrant.Id, out int newTier))
                {
                    if (newTier > 0 && newTier != entrant.FinalTier)
                    {
                        entrant.FinalTier = newTier;
                    }
                }
            }

            await _context.SaveChangesAsync();
            return RedirectToPage(new { id });
        }

        public async Task<IActionResult> OnPostRemoveEntrantAsync(int id, long entrantId)
        {
            var entrant = await _context.TournamentEntrants
                .FirstOrDefaultAsync(e => e.Id == entrantId && e.TournamentId == id);
            
            if (entrant != null)
            {
                // Check if entrant is already in a match or group
                bool hasMatches = await _context.Matches.AnyAsync(m => m.Player1Id == entrant.Id || m.Player2Id == entrant.Id || m.WinnerId == entrant.Id);
                bool hasGroups = await _context.GroupMembers.AnyAsync(gm => gm.EntrantId == entrant.Id);

                if (hasMatches || hasGroups)
                {
                    TempData["ErrorMessage"] = "Không thể xóa VĐV này vì sơ đồ thi đấu đã được tạo! Vui lòng sang tab 'Sơ đồ thi đấu', xóa vòng đấu (Stage) trước, sau đó mới có thể xóa VĐV.";
                    return RedirectToPage(new { id = id });
                }

                _context.TournamentEntrants.Remove(entrant);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Đã xóa VĐV thành công.";
            }

            return RedirectToPage(new { id = id });
        }
    }
}

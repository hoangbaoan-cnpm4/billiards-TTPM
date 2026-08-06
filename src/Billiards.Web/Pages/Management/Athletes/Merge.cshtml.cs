using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Billiards.Web.Pages.Management.Athletes
{
    public class MergeModel : PageModel
    {
        private readonly AppDbContext _context;
        private readonly IAuditLogService _audit;

        public MergeModel(AppDbContext context, IAuditLogService audit)
        {
            _context = context;
            _audit = audit;
        }

        public Athlete SourceAthlete { get; set; } = null!;
        public IList<Athlete> TargetCandidates { get; set; } = new List<Athlete>();

        [BindProperty]
        public Guid TargetId { get; set; }

        [BindProperty]
        public string Reason { get; set; } = string.Empty;

        public async Task<IActionResult> OnGetAsync(Guid id)
        {
            var athlete = await _context.Athletes.FindAsync(id);
            if (athlete == null || athlete.IsMerged) return NotFound();

            SourceAthlete = athlete;

            // Find candidates (same search name or just everyone else active)
            TargetCandidates = await _context.Athletes
                .Where(a => a.Id != id && !a.IsMerged && a.IsActive)
                .OrderByDescending(a => a.GlobalRating)
                .Take(50)
                .ToListAsync();

            return Page();
        }

        public async Task<IActionResult> OnPostAsync(Guid id)
        {
            var source = await _context.Athletes.FindAsync(id);
            var target = await _context.Athletes.FindAsync(TargetId);

            if (source == null || target == null || source.IsMerged || target.IsMerged)
            {
                ModelState.AddModelError("", "Dữ liệu không hợp lệ.");
                return await OnGetAsync(id);
            }

            if (string.IsNullOrWhiteSpace(Reason))
            {
                ModelState.AddModelError("Reason", "Bắt buộc nhập lý do gộp.");
                return await OnGetAsync(id);
            }

            // Check overlap
            var overlappingTournaments = await _context.TournamentEntrantMembers
                .Where(e => e.AthleteId == source.Id || e.AthleteId == target.Id)
                .Select(e => e.TournamentEntrant.TournamentId)
                .GroupBy(tid => tid)
                .AnyAsync(g => g.Count() > 1);

            if (overlappingTournaments)
            {
                ModelState.AddModelError("", "Không thể gộp vì hai hồ sơ này cùng tham gia một hoặc nhiều giải đấu.");
                return await OnGetAsync(id);
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                // Move Entrants
                var members = await _context.TournamentEntrantMembers.Where(e => e.AthleteId == source.Id).ToListAsync();
                foreach (var member in members)
                {
                    member.AthleteId = target.Id;
                }

                // Move Rating Transactions
                var ratings = await _context.RatingTransactions.Where(r => r.AthleteId == source.Id).ToListAsync();
                foreach (var rating in ratings)
                {
                    rating.AthleteId = target.Id;
                }

                // Update counts on Target (rough approximation for v1)
                target.RatedMatchCount += source.RatedMatchCount;
                
                // Mark source as merged
                source.IsMerged = true;
                source.MergedTargetId = target.Id;
                source.UpdatedAtUtc = DateTime.UtcNow;

                await _context.SaveChangesAsync();

                await _audit.LogAsync("Merge", "Athlete", source.Id.ToString(), $"Đã gộp vào {target.Id} ({target.DisplayName}). Lý do: {Reason}");

                await transaction.CommitAsync();

                TempData["SuccessMessage"] = $"Đã gộp hồ sơ {source.DisplayName} thành công.";
                return RedirectToPage("./Index");
            }
            catch (Exception)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError("", "Có lỗi xảy ra khi gộp dữ liệu.");
                return await OnGetAsync(id);
            }
        }
    }
}

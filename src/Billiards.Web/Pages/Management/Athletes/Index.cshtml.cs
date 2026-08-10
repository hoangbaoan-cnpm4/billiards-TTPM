using Billiards.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Billiards.Web.Pages.Management.Athletes
{
    public class IndexModel : PageModel
    {
        private readonly AppDbContext _context;
        private readonly Billiards.Web.Services.INameNormalizationService _nameNormalization;

        public IndexModel(AppDbContext context, Billiards.Web.Services.INameNormalizationService nameNormalization)
        {
            _context = context;
            _nameNormalization = nameNormalization;
        }

        public IList<Domain.Entities.Athlete> Athletes { get; set; } = default!;

        [BindProperty(SupportsGet = true)]
        public string? SearchTerm { get; set; }

        public async Task OnGetAsync()
        {
            var query = _context.Athletes.Where(a => !a.IsMerged);

            if (!string.IsNullOrWhiteSpace(SearchTerm))
            {
                var term = SearchTerm.Trim().ToLower();
                query = query.Where(a => a.NormalizedName.Contains(term) || a.SearchName.Contains(term));
            }

            Athletes = await query
                .OrderByDescending(a => a.GlobalRating)
                .ThenByDescending(a => a.RatedMatchCount)
                .Take(200)
                .ToListAsync();
        }

        public async Task<IActionResult> OnPostEditAsync(Guid id, string newName)
        {
            var trimmedName = newName?.Trim() ?? string.Empty;
            if (trimmedName.Length is < 2 or > 100 || trimmedName.Any(char.IsControl))
            {
                TempData["ErrorMessage"] = "Tên vận động viên phải từ 2 đến 100 ký tự và không chứa ký tự điều khiển.";
                return RedirectToPage();
            }

            var athlete = await _context.Athletes.FindAsync(id);
            if (athlete != null)
            {
                athlete.DisplayName = trimmedName;
                athlete.NormalizedName = _nameNormalization.NormalizeName(athlete.DisplayName);
                athlete.SearchName = _nameNormalization.CreateSearchName(athlete.NormalizedName);
                athlete.UpdatedAtUtc = DateTime.UtcNow;

                await _context.SaveChangesAsync();
            }

            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostDeleteAsync(Guid id)
        {
            var athlete = await _context.Athletes.FindAsync(id);
            if (athlete != null)
            {
                var hasMatches = await _context.TournamentEntrants.AnyAsync(e => e.AthleteId == id);
                if (hasMatches)
                {
                    // Soft delete or reject
                    TempData["ErrorMessage"] = $"Không thể xóa VĐV {athlete.DisplayName} vì họ đã tham gia giải đấu. Hãy sử dụng tính năng Gộp hồ sơ thay thế.";
                    return RedirectToPage();
                }

                _context.Athletes.Remove(athlete);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = $"Đã xóa thành công VĐV {athlete.DisplayName}.";
            }

            return RedirectToPage();
        }
    }
}

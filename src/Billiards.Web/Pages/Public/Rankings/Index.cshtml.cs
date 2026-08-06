using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Billiards.Web.Pages.Public.Rankings
{
    public class IndexModel : PageModel
    {
        private readonly AppDbContext _context;

        public IndexModel(AppDbContext context)
        {
            _context = context;
        }

        public IList<Athlete> Athletes { get; set; } = new List<Athlete>();

        public async Task OnGetAsync()
        {
            Athletes = await _context.Athletes
                .Where(a => a.IsActive && !a.IsMerged)
                .OrderByDescending(a => a.GlobalRating)
                .ThenByDescending(a => a.RatedMatchCount)
                .ToListAsync();
        }
    }
}

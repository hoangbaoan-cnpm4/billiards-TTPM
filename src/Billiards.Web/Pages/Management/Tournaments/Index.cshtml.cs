using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Billiards.Web.Pages.Management.Tournaments
{
    public class IndexModel : PageModel
    {
        private readonly AppDbContext _context;

        public IndexModel(AppDbContext context)
        {
            _context = context;
        }

        public IList<Tournament> Tournaments { get;set; } = default!;

        public async Task OnGetAsync()
        {
            Tournaments = await _context.Tournaments
                .OrderByDescending(t => t.ExpectedStartDate)
                .ToListAsync();
        }
    }
}

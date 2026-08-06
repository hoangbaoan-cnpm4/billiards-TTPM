using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Billiards.Web.Pages.Management.Audit
{
    public class IndexModel : PageModel
    {
        private readonly AppDbContext _context;

        public IndexModel(AppDbContext context)
        {
            _context = context;
        }

        public IList<AuditLog> Logs { get; set; } = default!;

        [BindProperty(SupportsGet = true)]
        public string? EntityType { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? EntityId { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? Username { get; set; }

        public async Task OnGetAsync()
        {
            var query = _context.AuditLogs.AsQueryable();

            if (!string.IsNullOrWhiteSpace(EntityType))
            {
                query = query.Where(a => a.EntityType == EntityType);
            }
            if (!string.IsNullOrWhiteSpace(EntityId))
            {
                query = query.Where(a => a.EntityId == EntityId);
            }
            if (!string.IsNullOrWhiteSpace(Username))
            {
                var uname = Username.Trim().ToLower();
                query = query.Where(a => a.UserName != null && a.UserName.ToLower().Contains(uname));
            }

            Logs = await query
                .OrderByDescending(a => a.CreatedAtUtc)
                .Take(200)
                .ToListAsync();
        }
    }
}

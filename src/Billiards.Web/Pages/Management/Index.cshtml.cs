using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Billiards.Web.Pages.Management
{
    public class IndexModel : PageModel
    {
        private readonly AppDbContext _context;

        public IndexModel(AppDbContext context)
        {
            _context = context;
        }

        public int TotalAthletes { get; set; }
        public int ActiveAthletes { get; set; }
        
        public int TotalTournaments { get; set; }
        public int OpenTournaments { get; set; }
        public int InProgressTournaments { get; set; }
        
        public int PendingRegistrations { get; set; }
        
        public IList<AuditLog> RecentLogs { get; set; } = new List<AuditLog>();
        public IList<Tournament> ActiveTournamentList { get; set; } = new List<Tournament>();

        public async Task<IActionResult> OnGetAsync()
        {
            TotalAthletes = await _context.Athletes.CountAsync(a => !a.IsMerged);
            ActiveAthletes = await _context.Athletes.CountAsync(a => !a.IsMerged && a.IsActive);
            
            TotalTournaments = await _context.Tournaments.CountAsync();
            OpenTournaments = await _context.Tournaments.CountAsync(t => t.Status == TournamentStatus.RegistrationOpen);
            InProgressTournaments = await _context.Tournaments.CountAsync(t => t.Status == TournamentStatus.InProgress || t.Status == TournamentStatus.SetupLocked);
            
            PendingRegistrations = await _context.RegistrationRequests
                .Where(r => r.Status == RegistrationRequestStatus.Pending)
                .CountAsync();
                
            RecentLogs = await _context.AuditLogs
                .OrderByDescending(l => l.CreatedAtUtc)
                .Take(5)
                .ToListAsync();
                
            ActiveTournamentList = await _context.Tournaments
                .Where(t => t.Status != TournamentStatus.Draft && t.Status != TournamentStatus.Cancelled && t.Status != TournamentStatus.Archived)
                .OrderByDescending(t => t.ExpectedStartDate)
                .Take(5)
                .ToListAsync();

            return Page();
        }
    }
}

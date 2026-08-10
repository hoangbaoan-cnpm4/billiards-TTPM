using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Billiards.Web.Pages;

public class IndexModel : PageModel
{
    private readonly AppDbContext _context;

    public IndexModel(AppDbContext context)
    {
        _context = context;
    }

    public List<Tournament> OpenRegistrationTournaments { get; set; } = new();
    public List<Tournament> InProgressTournaments { get; set; } = new();
    public List<Tournament> CompletedTournaments { get; set; } = new();
    public List<Athlete> TopAthletes { get; set; } = new();
    public List<Match> LiveMatches { get; set; } = new();

    public async Task OnGetAsync()
    {
        OpenRegistrationTournaments = await _context.Tournaments
            .Where(t => t.Status == TournamentStatus.RegistrationOpen)
            .OrderBy(t => t.RegistrationCloseAtUtc)
            .ToListAsync();

        InProgressTournaments = await _context.Tournaments
            .Where(t => t.Status == TournamentStatus.InProgress || t.Status == TournamentStatus.RegistrationClosed || t.Status == TournamentStatus.SetupLocked)
            .OrderBy(t => t.ExpectedStartDate)
            .ToListAsync();

        CompletedTournaments = await _context.Tournaments
            .Where(t => t.Status == TournamentStatus.Completed || t.Status == TournamentStatus.Archived)
            .OrderByDescending(t => t.ExpectedEndDate)
            .Take(5)
            .ToListAsync();

        TopAthletes = await _context.Athletes
            .Where(a => a.IsActive && !a.IsMerged)
            .OrderByDescending(a => a.GlobalRating)
            .ThenByDescending(a => a.RatedMatchCount)
            .Take(10)
            .ToListAsync();

        LiveMatches = await _context.Matches
            .Include(m => m.Tournament)
            .Include(m => m.Player1!).ThenInclude(e => e.Members).ThenInclude(mem => mem.Athlete)
            .Include(m => m.Player2!).ThenInclude(e => e.Members).ThenInclude(mem => mem.Athlete)
            .Where(m => m.Status == MatchStatus.InProgress)
            .OrderByDescending(m => m.StartedAtUtc)
            .Take(4)
            .ToListAsync();
    }
}

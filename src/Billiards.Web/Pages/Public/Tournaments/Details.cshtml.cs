using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Billiards.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Billiards.Web.Pages.Public.Tournaments
{
    public class DetailsModel : PageModel
    {
        private readonly AppDbContext _context;
        private readonly IStandingsService _standingsService;
        private readonly IMarkdownService _markdownService;

        public DetailsModel(AppDbContext context, IStandingsService standingsService, IMarkdownService markdownService)
        {
            _context = context;
            _standingsService = standingsService;
            _markdownService = markdownService;
        }

        public Tournament Tournament { get; set; } = null!;
        public IList<TournamentEntrant> Entrants { get; set; } = new List<TournamentEntrant>();
        public IList<TournamentStage> Stages { get; set; } = new List<TournamentStage>();
        public IList<Match> Matches { get; set; } = new List<Match>();
        public IList<TournamentGroup> Groups { get; set; } = new List<TournamentGroup>();
        public IList<StandingEntry> Leaderboard { get; set; } = new List<StandingEntry>();
        public Dictionary<int, IReadOnlyList<StandingEntry>> GroupStandings { get; set; } = new();
        public IList<TournamentPrize> Prizes { get; set; } = new List<TournamentPrize>();
        public IList<TournamentSponsor> Sponsors { get; set; } = new List<TournamentSponsor>();
        public string RulesHtml { get; private set; } = string.Empty;

        public async Task<IActionResult> OnGetAsync(string slug)
        {
            var tournament = await _context.Tournaments
                .FirstOrDefaultAsync(t => t.Slug == slug);

            if (tournament == null) return NotFound();

            Tournament = tournament;
            RulesHtml = _markdownService.ToSafeHtml(tournament.RulesContent);

            Entrants = await _context.TournamentEntrants
                .AsNoTracking()
                .Include(e => e.Members).ThenInclude(mem => mem.Athlete)
                .Where(e => e.TournamentId == tournament.Id)
                .OrderBy(e => e.FinalTier)
                .ThenByDescending(e => e.RatingSnapshot)
                .ToListAsync();

            Stages = await _context.TournamentStages
                .AsNoTracking()
                .Where(s => s.TournamentId == tournament.Id)
                .OrderBy(s => s.Sequence)
                .ToListAsync();

            Matches = await _context.Matches
                .AsNoTracking()
                .Include(m => m.Player1!).ThenInclude(p => p.Members).ThenInclude(mem => mem.Athlete)
                .Include(m => m.Player2!).ThenInclude(p => p.Members).ThenInclude(mem => mem.Athlete)
                .Where(m => m.TournamentId == tournament.Id)
                .ToListAsync();

            Groups = await _context.TournamentGroups
                .AsNoTracking()
                .Include(g => g.Members).ThenInclude(m => m.Entrant).ThenInclude(e => e.Members).ThenInclude(mem => mem.Athlete)
                .Where(g => g.Stage.TournamentId == tournament.Id)
                .OrderBy(g => g.Name)
                .ToListAsync();

            Prizes = await _context.TournamentPrizes
                .Where(p => p.TournamentId == tournament.Id)
                .OrderByDescending(p => p.Amount)
                .ToListAsync();

            Sponsors = await _context.TournamentSponsors
                .Where(s => s.TournamentId == tournament.Id)
                .OrderBy(s => s.Tier).ThenBy(s => s.Name)
                .ToListAsync();

            foreach (var group in Groups)
            {
                var groupMatches = Matches.Where(m => m.GroupId == group.Id).ToList();
                var stage = Stages.FirstOrDefault(s => s.Id == group.StageId);
                if (stage is null)
                {
                    continue;
                }

                var standings = _standingsService.Calculate(
                    stage,
                    group.Members.Select(member => member.Entrant),
                    groupMatches);
                GroupStandings[group.Id] = standings;
                var memberByEntrantId = group.Members.ToDictionary(member => member.EntrantId);
                foreach (var standing in standings)
                {
                    var member = memberByEntrantId[standing.Entrant.Id];
                    member.Points = standing.Points;
                    member.GamesWon = standing.GamesWon;
                    member.GamesLost = standing.GamesLost;
                    member.Rank = standing.Rank;
                }

                group.Members = standings
                    .Select(standing => memberByEntrantId[standing.Entrant.Id])
                    .ToList();
            }

            Leaderboard = _standingsService
                .CalculateTournament(Entrants, Stages, Matches)
                .ToList();

            return Page();
        }
    }
}

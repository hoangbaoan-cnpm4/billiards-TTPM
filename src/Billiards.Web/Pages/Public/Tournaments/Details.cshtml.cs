using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Billiards.Web.Pages.Public.Tournaments
{
    public class LeaderboardEntry
    {
        public TournamentEntrant Entrant { get; set; } = null!;
        public int MatchesWon { get; set; }
        public int MatchesLost { get; set; }
        public int GamesWon { get; set; }
        public int GamesLost { get; set; }
        public int Difference => GamesWon - GamesLost;
        public int Points { get; set; }
    }

    public class DetailsModel : PageModel
    {
        private readonly AppDbContext _context;

        public DetailsModel(AppDbContext context)
        {
            _context = context;
        }

        public Tournament Tournament { get; set; } = null!;
        public IList<TournamentEntrant> Entrants { get; set; } = new List<TournamentEntrant>();
        public IList<TournamentStage> Stages { get; set; } = new List<TournamentStage>();
        public IList<Match> Matches { get; set; } = new List<Match>();
        public IList<TournamentGroup> Groups { get; set; } = new List<TournamentGroup>();
        public IList<LeaderboardEntry> Leaderboard { get; set; } = new List<LeaderboardEntry>();
        public IList<TournamentPrize> Prizes { get; set; } = new List<TournamentPrize>();
        public IList<TournamentSponsor> Sponsors { get; set; } = new List<TournamentSponsor>();

        public async Task<IActionResult> OnGetAsync(string slug)
        {
            var tournament = await _context.Tournaments
                .FirstOrDefaultAsync(t => t.Slug == slug);

            if (tournament == null) return NotFound();

            Tournament = tournament;

            Entrants = await _context.TournamentEntrants
                .Include(e => e.Members).ThenInclude(mem => mem.Athlete)
                .Where(e => e.TournamentId == tournament.Id)
                .OrderBy(e => e.FinalTier)
                .ThenByDescending(e => e.RatingSnapshot)
                .ToListAsync();

            Stages = await _context.TournamentStages
                .Where(s => s.TournamentId == tournament.Id)
                .OrderBy(s => s.Sequence)
                .ToListAsync();

            Matches = await _context.Matches
                .Include(m => m.Player1).ThenInclude(p => p.Members).ThenInclude(mem => mem.Athlete)
                .Include(m => m.Player2).ThenInclude(p => p.Members).ThenInclude(mem => mem.Athlete)
                .Where(m => m.TournamentId == tournament.Id)
                .ToListAsync();

            Groups = await _context.TournamentGroups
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

            // Dynamic points calculation for groups
            foreach (var group in Groups)
            {
                var groupMatches = Matches.Where(m => m.GroupId == group.Id).ToList();
                var stage = Stages.FirstOrDefault(s => s.Id == group.StageId);

                foreach (var member in group.Members)
                {
                    int won = groupMatches.Count(m => m.WinnerId == member.EntrantId && m.Status == MatchStatus.Confirmed);
                    int walkovers = groupMatches.Count(m => m.WinnerId == member.EntrantId && m.Status == MatchStatus.Walkover);
                    int lost = groupMatches.Count(m => m.WinnerId != null && m.WinnerId != member.EntrantId && (m.Status == MatchStatus.Confirmed || m.Status == MatchStatus.Walkover));

                    if (stage != null)
                    {
                        member.Points = (won * stage.PointsForWin) + (walkovers * stage.PointsForWalkover) + (lost * stage.PointsForLoss);
                    }
                    else
                    {
                        member.Points = won;
                    }

                    member.GamesWon = groupMatches
                        .Where(m => m.Status == MatchStatus.Confirmed && (m.Player1Id == member.EntrantId || m.Player2Id == member.EntrantId))
                        .Sum(m => m.Player1Id == member.EntrantId ? m.Player1Score - m.Player2Score : m.Player2Score - m.Player1Score);
                }
                
                if (stage?.TieBreakerRule == TieBreakerRule.GamesWon)
                {
                    group.Members = group.Members
                        .OrderByDescending(m => m.Points)
                        .ThenByDescending(m => groupMatches.Where(gm => gm.Status == MatchStatus.Confirmed && (gm.Player1Id == m.EntrantId || gm.Player2Id == m.EntrantId)).Sum(gm => gm.Player1Id == m.EntrantId ? gm.Player1Score : gm.Player2Score))
                        .ToList();
                }
                else
                {
                    group.Members = group.Members
                        .OrderByDescending(m => m.Points)
                        .ThenByDescending(m => m.GamesWon)
                        .ToList();
                }
            }

            // Calculate global leaderboard
            Leaderboard = Entrants.Select(e =>
            {
                var entrantMatches = Matches.Where(m => (m.Status == MatchStatus.Confirmed || m.Status == MatchStatus.Walkover) && (m.Player1Id == e.Id || m.Player2Id == e.Id)).ToList();
                var wonMatches = entrantMatches.Where(m => m.WinnerId == e.Id && m.Status == MatchStatus.Confirmed).ToList();
                var walkoverMatches = entrantMatches.Where(m => m.WinnerId == e.Id && m.Status == MatchStatus.Walkover).ToList();
                var lostMatches = entrantMatches.Where(m => m.WinnerId != null && m.WinnerId != e.Id).ToList();

                int gamesWon = 0;
                int gamesLost = 0;
                int totalPoints = 0;

                foreach (var m in entrantMatches)
                {
                    var stage = Stages.FirstOrDefault(s => s.Id == m.StageId);
                    int ptsForWin = stage?.PointsForWin ?? 3;
                    int ptsForLoss = stage?.PointsForLoss ?? 0;
                    int ptsForWalkover = stage?.PointsForWalkover ?? 3;

                    if (m.WinnerId == e.Id)
                    {
                        totalPoints += m.Status == MatchStatus.Walkover ? ptsForWalkover : ptsForWin;
                    }
                    else if (m.WinnerId != null)
                    {
                        totalPoints += ptsForLoss;
                    }

                    if (m.Player1Id == e.Id)
                    {
                        gamesWon += m.Player1Score;
                        gamesLost += m.Player2Score;
                    }
                    else
                    {
                        gamesWon += m.Player2Score;
                        gamesLost += m.Player1Score;
                    }
                }

                return new LeaderboardEntry
                {
                    Entrant = e,
                    MatchesWon = wonMatches.Count + walkoverMatches.Count,
                    MatchesLost = lostMatches.Count,
                    GamesWon = gamesWon,
                    GamesLost = gamesLost,
                    Points = totalPoints
                };
            })
            .OrderByDescending(l => l.Points)
            .ThenByDescending(l => l.Difference)
            .ThenByDescending(l => l.GamesWon)
            .ToList();

            return Page();
        }
    }
}

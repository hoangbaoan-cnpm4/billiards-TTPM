using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading.Tasks;

namespace Billiards.Web.Services
{
    public class RatingService : IRatingService
    {
        private readonly AppDbContext _context;

        public RatingService(AppDbContext context)
        {
            _context = context;
        }

        public async Task CalculateAndApplyRatingAsync(int matchId)
        {
            var match = await _context.Matches
                .Include(m => m.Player1).ThenInclude(p => p.Members).ThenInclude(mem => mem.Athlete)
                .Include(m => m.Player2).ThenInclude(p => p.Members).ThenInclude(mem => mem.Athlete)
                .Include(m => m.Tournament)
                .FirstOrDefaultAsync(m => m.Id == matchId);

            if (match == null || match.Status != MatchStatus.Confirmed)
                return;

            if (match.Player1 == null || match.Player2 == null)
                return;

            // Only rate if tournament is rated, match is completed naturally (not walkover)
            // Wait, we just transitioned this to Confirmed from AwaitingConfirmation (which came from Completed).
            if (!match.Tournament.IsRated) return;

            var athleteA = match.Player1.Athlete;
            var athleteB = match.Player2.Athlete;

            int RA = athleteA.GlobalRating;
            int RB = athleteB.GlobalRating;

            // Physical racks won (excluding handicap)
            // match.Player1Score is TOTAL score (Handicap + Racks Won)
            // So Racks Won = Total Score - Handicap
            int WA = match.Player1Score - (match.HandicapA ?? 0);
            int WB = match.Player2Score - (match.HandicapB ?? 0);
            
            if (WA < 0) WA = 0;
            if (WB < 0) WB = 0;

            int N = WA + WB;
            if (N == 0) return; // No actual racks played, no rating change

            double EA = 1.0 / (1.0 + Math.Pow(10, (RB - RA) / 400.0));
            double EB = 1.0 - EA;

            int K = (athleteA.RatedMatchCount < 10 || athleteB.RatedMatchCount < 10) ? 8 : 4;

            double rawDeltaA = K * (WA - N * EA);
            int deltaA = (int)Math.Round(rawDeltaA, MidpointRounding.AwayFromZero);

            // Limit to [-32, 32]
            if (deltaA > 32) deltaA = 32;
            if (deltaA < -32) deltaA = -32;

            int deltaB = -deltaA;

            // Create transactions
            var transA = new RatingTransaction
            {
                AthleteId = athleteA.Id,
                MatchId = match.Id,
                RatingBefore = RA,
                Delta = deltaA,
                RatingAfter = RA + deltaA,
                RacksWon = WA,
                OpponentRacksWon = WB,
                KFactor = K
            };

            var transB = new RatingTransaction
            {
                AthleteId = athleteB.Id,
                MatchId = match.Id,
                RatingBefore = RB,
                Delta = deltaB,
                RatingAfter = RB + deltaB,
                RacksWon = WB,
                OpponentRacksWon = WA,
                KFactor = K
            };

            _context.RatingTransactions.Add(transA);
            _context.RatingTransactions.Add(transB);

            // Update athletes
            athleteA.GlobalRating = transA.RatingAfter;
            athleteA.RatedMatchCount += 1;

            athleteB.GlobalRating = transB.RatingAfter;
            athleteB.RatedMatchCount += 1;

            await _context.SaveChangesAsync();
        }

        public async Task RevertRatingAsync(int matchId)
        {
            var transactions = await _context.RatingTransactions
                .Where(rt => rt.MatchId == matchId)
                .Include(rt => rt.Athlete)
                .ToListAsync();

            if (!transactions.Any()) return;

            foreach (var trans in transactions)
            {
                var athlete = trans.Athlete;
                // Revert rating and match count
                athlete.GlobalRating = trans.RatingBefore;
                athlete.RatedMatchCount = Math.Max(0, athlete.RatedMatchCount - 1);
                
                _context.RatingTransactions.Remove(trans);
            }

            await _context.SaveChangesAsync();
        }
    }
}

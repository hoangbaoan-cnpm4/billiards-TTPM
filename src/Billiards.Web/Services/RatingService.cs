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
                .Include(m => m.Player1!).ThenInclude(p => p.Members).ThenInclude(mem => mem.Athlete)
                .Include(m => m.Player2!).ThenInclude(p => p.Members).ThenInclude(mem => mem.Athlete)
                .Include(m => m.Tournament)
                .FirstOrDefaultAsync(m => m.Id == matchId);

            if (match == null || match.Status != MatchStatus.Confirmed)
                return;

            if (match.Player1 == null || match.Player2 == null)
                return;

            // Only rate if tournament is rated, match is completed naturally (not walkover)
            // Wait, we just transitioned this to Confirmed from AwaitingConfirmation (which came from Completed).
            if (!match.Tournament.IsRated || match.Tournament.Format != TournamentFormat.Singles) return;

            // Confirm/retry must not apply the same match more than once.
            if (await _context.RatingTransactions.AnyAsync(transaction => transaction.MatchId == match.Id))
                return;

            var athleteA = match.Player1.Athlete;
            var athleteB = match.Player2.Athlete;
            if (athleteA is null || athleteB is null) return;

            int RA = athleteA.GlobalRating;
            int RB = athleteB.GlobalRating;

            // Rating only uses racks that were actually played and recorded.
            int WA = match.Player1ActualRacks;
            int WB = match.Player2ActualRacks;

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

        public async Task<RatingRevertResult> PrepareRevertLatestAsync(int matchId)
        {
            var transactions = await _context.RatingTransactions
                .Where(rt => rt.MatchId == matchId)
                .Include(rt => rt.Athlete)
                .ToListAsync();

            if (transactions.Count == 0)
                return new RatingRevertResult(true);

            if (transactions.Count != 2)
                return new RatingRevertResult(
                    false,
                    "Lịch sử rating của trận không đầy đủ. Không thể mở lại tự động.",
                    HasTransactions: true);

            foreach (var transaction in transactions)
            {
                var hasLaterTransaction = await _context.RatingTransactions.AnyAsync(candidate =>
                    candidate.AthleteId == transaction.AthleteId &&
                    candidate.MatchId != matchId &&
                    (candidate.CreatedAtUtc > transaction.CreatedAtUtc ||
                     candidate.CreatedAtUtc == transaction.CreatedAtUtc && candidate.Id > transaction.Id));
                if (hasLaterTransaction)
                {
                    return new RatingRevertResult(
                        false,
                        $"Không thể mở lại trận cũ vì {transaction.Athlete.DisplayName} đã có trận tính rating phát sinh sau đó.",
                        HasTransactions: true);
                }

                if (transaction.Athlete.GlobalRating != transaction.RatingAfter)
                {
                    return new RatingRevertResult(
                        false,
                        $"Rating hiện tại của {transaction.Athlete.DisplayName} không khớp lịch sử. Cần kiểm tra dữ liệu trước khi mở lại.",
                        HasTransactions: true);
                }
            }

            foreach (var trans in transactions)
            {
                var athlete = trans.Athlete;
                athlete.GlobalRating = trans.RatingBefore;
                athlete.RatedMatchCount = Math.Max(0, athlete.RatedMatchCount - 1);
                _context.RatingTransactions.Remove(trans);
            }

            return new RatingRevertResult(true, HasTransactions: true);
        }

        public async Task RebuildAllFromHistoryAsync(CancellationToken cancellationToken = default)
        {
            var existingTransactions = await _context.RatingTransactions
                .OrderBy(transaction => transaction.CreatedAtUtc)
                .ThenBy(transaction => transaction.Id)
                .ToListAsync(cancellationToken);
            if (existingTransactions.Count == 0) return;

            var invalidMatch = existingTransactions
                .GroupBy(transaction => transaction.MatchId)
                .FirstOrDefault(group => group.Count() != 2);
            if (invalidMatch is not null)
                throw new InvalidOperationException(
                    $"Lịch sử rating của trận {invalidMatch.Key} không đủ hai giao dịch để rebuild.");

            var initialRatingByAthlete = existingTransactions
                .GroupBy(transaction => transaction.AthleteId)
                .ToDictionary(
                    group => group.Key,
                    group => group
                        .OrderBy(transaction => transaction.CreatedAtUtc)
                        .ThenBy(transaction => transaction.Id)
                        .First().RatingBefore);
            var matchHistory = existingTransactions
                .GroupBy(transaction => transaction.MatchId)
                .Select(group => new
                {
                    MatchId = group.Key,
                    CreatedAtUtc = group.Min(transaction => transaction.CreatedAtUtc),
                    FirstTransactionId = group.Min(transaction => transaction.Id)
                })
                .OrderBy(item => item.CreatedAtUtc)
                .ThenBy(item => item.FirstTransactionId)
                .ToList();

            var athleteIds = initialRatingByAthlete.Keys.ToList();
            var athletes = await _context.Athletes
                .Where(athlete => athleteIds.Contains(athlete.Id))
                .ToListAsync(cancellationToken);
            if (athletes.Count != athleteIds.Count)
                throw new InvalidOperationException("Lịch sử rating tham chiếu vận động viên không tồn tại.");

            foreach (var athlete in athletes)
            {
                athlete.GlobalRating = initialRatingByAthlete[athlete.Id];
                athlete.RatedMatchCount = 0;
            }

            _context.RatingTransactions.RemoveRange(existingTransactions);
            await _context.SaveChangesAsync(cancellationToken);

            foreach (var historyItem in matchHistory)
            {
                await CalculateAndApplyRatingAsync(historyItem.MatchId);
                var rebuiltTransactions = await _context.RatingTransactions
                    .Where(transaction => transaction.MatchId == historyItem.MatchId)
                    .ToListAsync(cancellationToken);
                if (rebuiltTransactions.Count != 2)
                    throw new InvalidOperationException(
                        $"Không thể rebuild đầy đủ rating cho trận {historyItem.MatchId}.");
                foreach (var transaction in rebuiltTransactions)
                {
                    transaction.CreatedAtUtc = historyItem.CreatedAtUtc;
                }
                await _context.SaveChangesAsync(cancellationToken);
            }
        }
    }
}

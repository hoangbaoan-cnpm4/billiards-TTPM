using Billiards.Web.Data;
using Billiards.Web.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Billiards.Web.Services;

public sealed class AthleteStatsService : IAthleteStatsService
{
    private readonly AppDbContext _context;

    public AthleteStatsService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<AthleteStats?> GetStatsAsync(Guid athleteId, CancellationToken ct = default)
    {
        var athleteExists = await _context.Athletes
            .AsNoTracking()
            .AnyAsync(athlete => athlete.Id == athleteId && !athlete.IsMerged, ct);
        if (!athleteExists) return null;

        var entrantIds = await _context.TournamentEntrantMembers
            .AsNoTracking()
            .Where(member => member.AthleteId == athleteId)
            .Select(member => member.TournamentEntrantId)
            .ToListAsync(ct);
        var entrantIdSet = entrantIds.ToHashSet();

        // Chỉ lấy scalar cần cho thống kê; không materialize Player/Members/Athlete graph.
        var matches = await _context.Matches
            .AsNoTracking()
            .Where(match =>
                (match.Player1Id.HasValue && entrantIds.Contains(match.Player1Id.Value)) ||
                (match.Player2Id.HasValue && entrantIds.Contains(match.Player2Id.Value)))
            .Where(match => match.Status == MatchStatus.Confirmed || match.Status == MatchStatus.Walkover)
            .OrderByDescending(match => match.CompletedAtUtc)
            .Select(match => new MatchSnapshot(
                match.Player1Id,
                match.Player2Id,
                match.WinnerId,
                match.Status,
                match.Player1ActualRacks,
                match.Player2ActualRacks))
            .ToListAsync(ct);

        var opponentEntrantIds = matches
            .Select(match => match.Player1Id.HasValue && entrantIdSet.Contains(match.Player1Id.Value)
                ? match.Player2Id
                : match.Player1Id)
            .Where(entrantId => entrantId.HasValue)
            .Select(entrantId => entrantId!.Value)
            .Distinct()
            .ToList();
        var opponentRows = await _context.TournamentEntrantMembers
            .AsNoTracking()
            .Where(member => opponentEntrantIds.Contains(member.TournamentEntrantId) &&
                             member.AthleteId != athleteId)
            .Select(member => new OpponentSnapshot(
                member.TournamentEntrantId,
                member.AthleteId,
                member.Athlete.DisplayName))
            .ToListAsync(ct);
        var opponentByEntrantId = opponentRows
            .GroupBy(opponent => opponent.EntrantId)
            .ToDictionary(group => group.Key, group => group.First());

        var totalWins = 0;
        var totalLosses = 0;
        var totalWalkovers = 0;
        var totalRacksWon = 0;
        var totalRacksLost = 0;
        var headToHead = new Dictionary<Guid, HeadToHeadAccumulator>();

        foreach (var match in matches)
        {
            var isPlayer1 = match.Player1Id.HasValue && entrantIdSet.Contains(match.Player1Id.Value);
            var won = match.WinnerId.HasValue && entrantIdSet.Contains(match.WinnerId.Value);
            var lost = match.WinnerId.HasValue && !won;
            var isWalkover = match.Status == MatchStatus.Walkover;

            if (won) totalWins++;
            else if (lost) totalLosses++;
            if (isWalkover) totalWalkovers++;
            if (!isWalkover)
            {
                totalRacksWon += isPlayer1 ? match.Player1ActualRacks : match.Player2ActualRacks;
                totalRacksLost += isPlayer1 ? match.Player2ActualRacks : match.Player1ActualRacks;
            }

            var opponentEntrantId = isPlayer1 ? match.Player2Id : match.Player1Id;
            if (!opponentEntrantId.HasValue ||
                !opponentByEntrantId.TryGetValue(opponentEntrantId.Value, out var opponent))
            {
                continue;
            }

            if (!headToHead.TryGetValue(opponent.AthleteId, out var accumulator))
            {
                accumulator = new HeadToHeadAccumulator(opponent.Name);
                headToHead[opponent.AthleteId] = accumulator;
            }

            if (won) accumulator.Wins++;
            else if (lost) accumulator.Losses++;
        }

        var totalMatches = matches.Count;
        var topHeadToHead = headToHead
            .Select(pair => new HeadToHeadEntry(
                pair.Key,
                pair.Value.Name,
                pair.Value.Wins,
                pair.Value.Losses))
            .OrderByDescending(entry => entry.WinsVs + entry.LossesVs)
            .ThenBy(entry => entry.OpponentName)
            .Take(5)
            .ToList();

        var entrantTournamentRows = await _context.TournamentEntrants
            .AsNoTracking()
            .Where(entrant => entrantIds.Contains(entrant.Id))
            .Select(entrant => new
            {
                entrant.TournamentId,
                TournamentName = entrant.Tournament.Name,
                entrant.Tournament.ExpectedStartDate
            })
            .ToListAsync(ct);
        var tournamentIds = entrantTournamentRows
            .Select(row => row.TournamentId)
            .Distinct()
            .ToList();
        var entrantCountsByTournament = await _context.TournamentEntrants
            .AsNoTracking()
            .Where(entrant => tournamentIds.Contains(entrant.TournamentId))
            .GroupBy(entrant => entrant.TournamentId)
            .Select(group => new { TournamentId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.TournamentId, row => row.Count, ct);
        var tournamentResults = entrantTournamentRows
            .OrderByDescending(row => row.ExpectedStartDate)
            .Select(row => new TournamentResult(
                row.TournamentId,
                row.TournamentName,
                null,
                entrantCountsByTournament.GetValueOrDefault(row.TournamentId)))
            .ToList();

        var ratingHistory = await _context.RatingTransactions
            .AsNoTracking()
            .Where(transaction => transaction.AthleteId == athleteId)
            .OrderByDescending(transaction => transaction.CreatedAtUtc)
            .Take(20)
            .Select(transaction => new RatingPoint(
                transaction.MatchId,
                transaction.CreatedAtUtc,
                transaction.RatingBefore,
                transaction.Delta,
                transaction.RatingAfter))
            .ToListAsync(ct);
        ratingHistory.Reverse();

        return new AthleteStats(
            totalMatches,
            totalWins,
            totalLosses,
            totalWalkovers,
            totalMatches == 0 ? 0 : (double)totalWins / totalMatches * 100,
            totalMatches == 0 ? 0 : (double)totalRacksWon / totalMatches,
            totalMatches == 0 ? 0 : (double)totalRacksLost / totalMatches,
            topHeadToHead,
            tournamentResults,
            ratingHistory);
    }

    private sealed record MatchSnapshot(
        int? Player1Id,
        int? Player2Id,
        int? WinnerId,
        MatchStatus Status,
        int Player1ActualRacks,
        int Player2ActualRacks);

    private sealed record OpponentSnapshot(int EntrantId, Guid AthleteId, string Name);

    private sealed class HeadToHeadAccumulator(string name)
    {
        public string Name { get; } = name;
        public int Wins { get; set; }
        public int Losses { get; set; }
    }
}

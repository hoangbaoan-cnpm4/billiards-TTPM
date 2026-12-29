using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;

namespace Billiards.Web.Services;

public sealed class StandingsService : IStandingsService
{
    public IReadOnlyList<StandingEntry> Calculate(
        TournamentStage stage,
        IEnumerable<TournamentEntrant> entrants,
        IEnumerable<Match> matches)
    {
        ArgumentNullException.ThrowIfNull(stage);

        var entrantList = entrants
            .GroupBy(entrant => entrant.Id)
            .Select(group => group.First())
            .ToList();
        var finalMatches = matches.Where(IsFinalResult).ToList();
        var entries = entrantList.ToDictionary(
            entrant => entrant.Id,
            entrant => new StandingEntry { Entrant = entrant });

        foreach (var match in finalMatches)
        {
            ApplyMatch(entries, match, stage);
        }

        var ordered = OrderEntries(entries.Values, finalMatches, stage).ToList();
        AssignRanks(ordered);
        return ordered;
    }

    public IReadOnlyList<StandingEntry> CalculateTournament(
        IEnumerable<TournamentEntrant> entrants,
        IEnumerable<TournamentStage> stages,
        IEnumerable<Match> matches)
    {
        var entrantList = entrants
            .GroupBy(entrant => entrant.Id)
            .Select(group => group.First())
            .ToList();
        var orderedStages = stages.OrderBy(stage => stage.Sequence).ThenBy(stage => stage.Id).ToList();
        var stageById = orderedStages.ToDictionary(stage => stage.Id);
        var finalMatches = matches.Where(IsFinalResult).ToList();
        var entries = entrantList
            .ToDictionary(
                entrant => entrant.Id,
                entrant => new StandingEntry { Entrant = entrant });

        foreach (var match in finalMatches)
        {
            if (stageById.TryGetValue(match.StageId, out var stage))
            {
                ApplyMatch(entries, match, stage);
            }
        }

        var stageRanks = orderedStages
            .Select(stage => Calculate(
                    stage,
                    entrantList,
                    finalMatches.Where(match => match.StageId == stage.Id))
                .ToDictionary(entry => entry.Entrant.Id, entry => entry.Rank))
            .ToList();
        var comparer = Comparer<StandingEntry>.Create((left, right) =>
            CompareTournamentEntries(left, right, stageRanks, includeStableId: true));
        var ordered = entries.Values
            .OrderBy(entry => entry, comparer)
            .ToList();
        AssignRanks(ordered, (left, right) =>
            CompareTournamentEntries(left, right, stageRanks, includeStableId: false) == 0);
        return ordered;
    }

    private static int CompareTournamentEntries(
        StandingEntry left,
        StandingEntry right,
        IReadOnlyList<Dictionary<int, int>> stageRanks,
        bool includeStableId)
    {
        var comparison = right.Points.CompareTo(left.Points);
        if (comparison != 0) return comparison;

        foreach (var ranks in stageRanks)
        {
            comparison = ranks[left.Entrant.Id].CompareTo(ranks[right.Entrant.Id]);
            if (comparison != 0) return comparison;
        }

        comparison = right.Difference.CompareTo(left.Difference);
        if (comparison != 0) return comparison;
        comparison = right.GamesWon.CompareTo(left.GamesWon);
        if (comparison != 0) return comparison;
        comparison = right.MatchesWon.CompareTo(left.MatchesWon);
        if (comparison != 0 || !includeStableId) return comparison;
        return left.Entrant.Id.CompareTo(right.Entrant.Id);
    }

    private static IEnumerable<StandingEntry> OrderEntries(
        IEnumerable<StandingEntry> entries,
        IReadOnlyCollection<Match> finalMatches,
        TournamentStage stage)
    {
        foreach (var pointsGroup in entries
                     .GroupBy(entry => entry.Points)
                     .OrderByDescending(group => group.Key))
        {
            IEnumerable<StandingEntry> orderedGroup;
            if (stage.TieBreakerRule == TieBreakerRule.HeadToHead && pointsGroup.Count() > 1)
            {
                var tiedIds = pointsGroup.Select(entry => entry.Entrant.Id).ToHashSet();
                var headToHead = tiedIds.ToDictionary(id => id, _ => new TieBreakMetrics());

                foreach (var match in finalMatches.Where(match =>
                             match.Player1Id.HasValue && tiedIds.Contains(match.Player1Id.Value) &&
                             match.Player2Id.HasValue && tiedIds.Contains(match.Player2Id.Value)))
                {
                    ApplyTieBreakMatch(headToHead, match, stage);
                }

                orderedGroup = pointsGroup
                    .OrderByDescending(entry => headToHead[entry.Entrant.Id].Points)
                    .ThenByDescending(entry => headToHead[entry.Entrant.Id].Difference)
                    .ThenByDescending(entry => headToHead[entry.Entrant.Id].GamesWon)
                    .ThenByDescending(entry => entry.Difference)
                    .ThenByDescending(entry => entry.GamesWon)
                    .ThenBy(entry => entry.Entrant.Id);
            }
            else if (stage.TieBreakerRule == TieBreakerRule.GamesWon)
            {
                orderedGroup = pointsGroup
                    .OrderByDescending(entry => entry.GamesWon)
                    .ThenByDescending(entry => entry.Difference)
                    .ThenByDescending(entry => entry.MatchesWon)
                    .ThenBy(entry => entry.Entrant.Id);
            }
            else
            {
                orderedGroup = pointsGroup
                    .OrderByDescending(entry => entry.Difference)
                    .ThenByDescending(entry => entry.GamesWon)
                    .ThenByDescending(entry => entry.MatchesWon)
                    .ThenBy(entry => entry.Entrant.Id);
            }

            foreach (var entry in orderedGroup)
            {
                yield return entry;
            }
        }
    }

    private static void ApplyMatch(
        IDictionary<int, StandingEntry> entries,
        Match match,
        TournamentStage stage)
    {
        if (match.Player1Id.HasValue && entries.TryGetValue(match.Player1Id.Value, out var player1))
        {
            ApplyResult(player1, match, isPlayer1: true, stage);
        }

        if (match.Player2Id.HasValue && entries.TryGetValue(match.Player2Id.Value, out var player2))
        {
            ApplyResult(player2, match, isPlayer1: false, stage);
        }
    }

    private static void ApplyResult(StandingEntry entry, Match match, bool isPlayer1, TournamentStage stage)
    {
        entry.MatchesPlayed++;

        if (match.Status != MatchStatus.Walkover)
        {
            entry.GamesWon += isPlayer1 ? match.Player1Score : match.Player2Score;
            entry.GamesLost += isPlayer1 ? match.Player2Score : match.Player1Score;
        }

        var entrantId = entry.Entrant.Id;
        if (match.Status == MatchStatus.Walkover)
        {
            if (match.WinnerId == entrantId)
            {
                entry.MatchesWon++;
                entry.WalkoverWins++;
                entry.Points += stage.PointsForWalkover;
            }
            else
            {
                entry.MatchesLost++;
                entry.Points += stage.PointsForLoss;
            }

            return;
        }

        var winnerId = ResolveWinner(match);
        if (!winnerId.HasValue)
        {
            entry.MatchesDrawn++;
            entry.Points += stage.PointsForDraw;
        }
        else if (winnerId == entrantId)
        {
            entry.MatchesWon++;
            entry.Points += stage.PointsForWin;
        }
        else
        {
            entry.MatchesLost++;
            entry.Points += stage.PointsForLoss;
        }
    }

    private static void ApplyTieBreakMatch(
        IDictionary<int, TieBreakMetrics> metrics,
        Match match,
        TournamentStage stage)
    {
        var p1 = metrics[match.Player1Id!.Value];
        var p2 = metrics[match.Player2Id!.Value];

        if (match.Status != MatchStatus.Walkover)
        {
            p1.GamesWon += match.Player1Score;
            p1.GamesLost += match.Player2Score;
            p2.GamesWon += match.Player2Score;
            p2.GamesLost += match.Player1Score;
        }

        if (match.Status == MatchStatus.Walkover)
        {
            if (match.WinnerId == match.Player1Id)
            {
                p1.Points += stage.PointsForWalkover;
                p2.Points += stage.PointsForLoss;
            }
            else
            {
                p2.Points += stage.PointsForWalkover;
                p1.Points += stage.PointsForLoss;
            }

            return;
        }

        var winnerId = ResolveWinner(match);
        if (!winnerId.HasValue)
        {
            p1.Points += stage.PointsForDraw;
            p2.Points += stage.PointsForDraw;
        }
        else if (winnerId == match.Player1Id)
        {
            p1.Points += stage.PointsForWin;
            p2.Points += stage.PointsForLoss;
        }
        else
        {
            p2.Points += stage.PointsForWin;
            p1.Points += stage.PointsForLoss;
        }
    }

    private static int? ResolveWinner(Match match)
    {
        if (match.WinnerId.HasValue)
        {
            return match.WinnerId;
        }

        if (match.Player1Score == match.Player2Score)
        {
            return null;
        }

        return match.Player1Score > match.Player2Score ? match.Player1Id : match.Player2Id;
    }

    private static bool IsFinalResult(Match match) =>
        match.Status is MatchStatus.Confirmed or MatchStatus.Completed or MatchStatus.Walkover;

    private static void AssignRanks(IList<StandingEntry> entries)
        => AssignRanks(entries, HasSameRankingMetrics);

    private static void AssignRanks(
        IList<StandingEntry> entries,
        Func<StandingEntry, StandingEntry, bool> hasSameRank)
    {
        for (var index = 0; index < entries.Count; index++)
        {
            if (index == 0 || !hasSameRank(entries[index - 1], entries[index]))
            {
                entries[index].Rank = index + 1;
            }
            else
            {
                entries[index].Rank = entries[index - 1].Rank;
            }
        }
    }

    private static bool HasSameRankingMetrics(StandingEntry left, StandingEntry right) =>
        left.Points == right.Points &&
        left.Difference == right.Difference &&
        left.GamesWon == right.GamesWon &&
        left.MatchesWon == right.MatchesWon;

    private sealed class TieBreakMetrics
    {
        public int Points { get; set; }
        public int GamesWon { get; set; }
        public int GamesLost { get; set; }
        public int Difference => GamesWon - GamesLost;
    }
}

namespace Billiards.Web.Services;

public interface IAthleteStatsService
{
    Task<AthleteStats?> GetStatsAsync(Guid athleteId, CancellationToken ct = default);
}

public sealed record AthleteStats(
    int TotalMatches,
    int TotalWins,
    int TotalLosses,
    int TotalWalkovers,
    double WinRatePct,
    double AvgActualRacksWon,
    double AvgActualRacksLost,
    IReadOnlyList<HeadToHeadEntry> HeadToHead,
    IReadOnlyList<TournamentResult> TournamentResults,
    IReadOnlyList<RatingPoint> RatingHistory);

public sealed record HeadToHeadEntry(
    Guid OpponentAthleteId,
    string OpponentName,
    int WinsVs,
    int LossesVs);

public sealed record TournamentResult(
    int TournamentId,
    string TournamentName,
    int? Placing,
    int EntrantCount);

public sealed record RatingPoint(
    int MatchId,
    DateTime MatchDate,
    int RatingBefore,
    int Delta,
    int RatingAfter);

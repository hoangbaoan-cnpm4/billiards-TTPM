using Billiards.Web.Domain.Entities;

namespace Billiards.Web.Services;

public interface IStandingsService
{
    IReadOnlyList<StandingEntry> Calculate(
        TournamentStage stage,
        IEnumerable<TournamentEntrant> entrants,
        IEnumerable<Match> matches);

    IReadOnlyList<StandingEntry> CalculateTournament(
        IEnumerable<TournamentEntrant> entrants,
        IEnumerable<TournamentStage> stages,
        IEnumerable<Match> matches);
}

public sealed class StandingEntry
{
    public required TournamentEntrant Entrant { get; init; }
    public int Rank { get; set; }
    public int MatchesPlayed { get; set; }
    public int MatchesWon { get; set; }
    public int MatchesDrawn { get; set; }
    public int MatchesLost { get; set; }
    public int WalkoverWins { get; set; }
    public int GamesWon { get; set; }
    public int GamesLost { get; set; }
    public int Difference => GamesWon - GamesLost;
    public int Points { get; set; }
}

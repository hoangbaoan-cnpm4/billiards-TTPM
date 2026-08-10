using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Billiards.Web.Services;

namespace Billiards.Tests.Services;

public class StandingsServiceTests
{
    private readonly StandingsService _service = new();

    [Fact]
    public void Calculate_UsesConfiguredWinDrawLossAndWalkoverPoints()
    {
        var stage = new TournamentStage
        {
            PointsForWin = 4,
            PointsForDraw = 2,
            PointsForLoss = 1,
            PointsForWalkover = 5
        };
        var entrants = Entrants(1, 2, 3);
        var matches = new[]
        {
            FinalMatch(1, 2, 5, 3, winnerId: 1),
            FinalMatch(1, 3, 4, 4, winnerId: null),
            new Match
            {
                Player1Id = 1,
                Player2Id = 3,
                WinnerId = 1,
                Status = MatchStatus.Walkover
            }
        };

        var standings = _service.Calculate(stage, entrants, matches);
        var player1 = standings.Single(entry => entry.Entrant.Id == 1);
        var player2 = standings.Single(entry => entry.Entrant.Id == 2);
        var player3 = standings.Single(entry => entry.Entrant.Id == 3);

        Assert.Equal(11, player1.Points);
        Assert.Equal(2, player1.MatchesWon);
        Assert.Equal(1, player1.MatchesDrawn);
        Assert.Equal(1, player1.WalkoverWins);
        Assert.Equal(1, player2.Points);
        Assert.Equal(3, player3.Points);
        Assert.Equal(9, player1.GamesWon);
        Assert.Equal(7, player1.GamesLost);
    }

    [Fact]
    public void Calculate_HeadToHeadTakesPriorityOverOverallRackDifference()
    {
        var stage = new TournamentStage { TieBreakerRule = TieBreakerRule.HeadToHead };
        var entrants = Entrants(1, 2);
        var matches = new[]
        {
            FinalMatch(1, 2, 5, 4, winnerId: 1),
            FinalMatch(1, 99, 0, 5, winnerId: 99),
            FinalMatch(2, 99, 5, 0, winnerId: 2)
        };

        var standings = _service.Calculate(stage, entrants, matches);

        Assert.Equal(1, standings[0].Entrant.Id);
        Assert.True(standings[0].Difference < standings[1].Difference);
    }

    [Fact]
    public void Calculate_GamesWonUsesRacksForInsteadOfRackDifference()
    {
        var stage = new TournamentStage { TieBreakerRule = TieBreakerRule.GamesWon };
        var entrants = Entrants(1, 2);
        var matches = new[]
        {
            FinalMatch(1, 99, 5, 4, winnerId: 1),
            FinalMatch(2, 98, 7, 6, winnerId: 2)
        };

        var standings = _service.Calculate(stage, entrants, matches);

        Assert.Equal(2, standings[0].Entrant.Id);
        Assert.Equal(7, standings[0].GamesWon);
    }

    [Fact]
    public void Calculate_AssignsSameRankWhenAllRankingMetricsAreEqual()
    {
        var stage = new TournamentStage();
        var entrants = Entrants(1, 2, 3);
        var matches = new[]
        {
            FinalMatch(1, 99, 5, 3, winnerId: 1),
            FinalMatch(2, 98, 5, 3, winnerId: 2),
            FinalMatch(3, 97, 4, 5, winnerId: 97)
        };

        var standings = _service.Calculate(stage, entrants, matches);

        Assert.Equal([1, 1, 3], standings.Select(entry => entry.Rank));
    }

    [Fact]
    public void CalculateTournament_UsesTieBreakerRuleConfiguredForStage()
    {
        var stage = new TournamentStage
        {
            Id = 10,
            Sequence = 1,
            TieBreakerRule = TieBreakerRule.GamesWon
        };
        var entrants = Entrants(1, 2);
        var matches = new[]
        {
            FinalMatch(1, 99, 5, 0, winnerId: 1, stageId: stage.Id),
            FinalMatch(2, 98, 8, 7, winnerId: 2, stageId: stage.Id)
        };

        var standings = _service.CalculateTournament(entrants, [stage], matches);

        Assert.Equal(2, standings[0].Entrant.Id);
        Assert.Equal(1, standings[0].Rank);
    }

    private static List<TournamentEntrant> Entrants(params int[] ids) =>
        ids.Select(id => new TournamentEntrant { Id = id }).ToList();

    private static Match FinalMatch(
        int player1Id,
        int player2Id,
        int player1Score,
        int player2Score,
        int? winnerId,
        int stageId = 0) =>
        new()
        {
            StageId = stageId,
            Player1Id = player1Id,
            Player2Id = player2Id,
            Player1Score = player1Score,
            Player2Score = player2Score,
            WinnerId = winnerId,
            Status = MatchStatus.Confirmed
        };
}

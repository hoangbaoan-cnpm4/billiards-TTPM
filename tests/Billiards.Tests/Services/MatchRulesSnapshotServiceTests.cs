using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Billiards.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace Billiards.Tests.Services;

public sealed class MatchRulesSnapshotServiceTests
{
    [Fact]
    public async Task ApplyAsync_does_not_lock_handicap_when_tiers_are_missing()
    {
        await using var context = CreateContext();
        var match = await SeedMatchAsync(context, player1Tier: null, player2Tier: 2, handicap: 1);
        var service = new MatchRulesSnapshotService(context);
        var stage = await context.TournamentStages.SingleAsync();

        await service.ApplyAsync([match], stage);

        Assert.False(match.HandicapSnapshotApplied);
        Assert.Equal(0, match.Player2HandicapRacks);
    }

    [Fact]
    public async Task EnsureReadyAsync_recomputes_handicap_for_scheduled_matches()
    {
        await using var context = CreateContext();
        var match = await SeedMatchAsync(context, player1Tier: 1, player2Tier: 2, handicap: 1);
        match.HandicapSnapshotApplied = true;
        match.Player1HandicapRacks = 0;
        match.Player2HandicapRacks = 0;
        match.Status = MatchStatus.Scheduled;
        await context.SaveChangesAsync();

        var service = new MatchRulesSnapshotService(context);
        await service.EnsureReadyAsync(match);

        Assert.True(match.HandicapSnapshotApplied);
        Assert.Equal(0, match.Player1HandicapRacks);
        Assert.Equal(1, match.Player2HandicapRacks);
        Assert.Equal(1, match.Player2Score);
    }

    private static AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new AppDbContext(options);
    }

    private static async Task<Match> SeedMatchAsync(
        AppDbContext context,
        int? player1Tier,
        int? player2Tier,
        int handicap)
    {
        var tournament = new Tournament
        {
            Id = 1,
            Name = "Handicap tournament",
            Slug = Guid.NewGuid().ToString("N"),
            GameType = PoolGameType.Pool8,
            Format = TournamentFormat.Singles
        };
        var stage = new TournamentStage
        {
            Id = 1,
            TournamentId = tournament.Id,
            Name = "Main",
            Sequence = 1,
            Type = StageType.SingleElimination,
            Race = 5,
            UseTournamentHandicapMatrix = true
        };
        var player1 = new TournamentEntrant { Id = 1, TournamentId = tournament.Id, FinalTier = player1Tier };
        var player2 = new TournamentEntrant { Id = 2, TournamentId = tournament.Id, FinalTier = player2Tier };
        var match = new Match
        {
            Id = 1,
            TournamentId = tournament.Id,
            StageId = stage.Id,
            Player1Id = player1.Id,
            Player2Id = player2.Id,
            Status = MatchStatus.Scheduled,
            Version = 1
        };

        context.AddRange(tournament, stage, player1, player2, match);
        context.TierHandicapRules.Add(new TierHandicapRule
        {
            Id = 1,
            TournamentId = tournament.Id,
            StrongerTier = 1,
            WeakerTier = 2,
            HandicapRacks = handicap
        });
        await context.SaveChangesAsync();
        return match;
    }
}

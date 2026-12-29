using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Billiards.Web.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Billiards.Tests.Services;

public sealed class MatchControlServiceTests
{
    [Fact]
    public async Task RecordRackAsync_rejects_a_match_that_has_not_started()
    {
        using var context = CreateContext();
        var match = await SeedMatchAsync(context, MatchStatus.Scheduled);
        var service = CreateService(context);

        var result = await service.RecordRackAsync(match.Id, match.Player1Id!.Value, match.Version, match.Player2Id);

        Assert.False(result.Success);
        Assert.Empty(context.MatchRacks);
        Assert.Equal(0, match.Player1Score);
    }

    [Fact]
    public async Task StartAsync_snapshots_rules_and_handicap_and_writes_audit()
    {
        using var context = CreateContext();
        var match = await SeedMatchAsync(context, MatchStatus.Scheduled, race: 5, player1Tier: 1, player2Tier: 3, handicap: 2);
        var service = CreateService(context);

        var result = await service.StartAsync(match.Id, match.Version);

        Assert.True(result.Success);
        Assert.Equal(MatchStatus.InProgress, match.Status);
        Assert.Equal(5, match.RaceTo);
        Assert.Equal(0, match.Player1HandicapRacks);
        Assert.Equal(2, match.Player2HandicapRacks);
        Assert.Equal(2, match.Player2Score);
        Assert.True(match.HandicapSnapshotApplied);
        Assert.Equal("MatchStarted", (await context.AuditLogs.SingleAsync()).Action);
    }

    [Fact]
    public async Task RecordRackAsync_rejects_an_entrant_outside_the_match()
    {
        using var context = CreateContext();
        var match = await SeedMatchAsync(context, MatchStatus.InProgress);
        var service = CreateService(context);

        var result = await service.RecordRackAsync(match.Id, 999, match.Version);

        Assert.False(result.Success);
        Assert.Empty(context.MatchRacks);
    }

    [Fact]
    public async Task RecordRackAsync_requires_the_first_breaker_to_be_selected()
    {
        using var context = CreateContext();
        var match = await SeedMatchAsync(context, MatchStatus.InProgress);
        var service = CreateService(context);

        var result = await service.RecordRackAsync(match.Id, match.Player1Id!.Value, match.Version);

        Assert.False(result.Success);
        Assert.Contains("phá rack đầu", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(context.MatchRacks);
    }

    [Fact]
    public async Task RecordRackAsync_rebuilds_actual_scores_from_rack_history()
    {
        using var context = CreateContext();
        var match = await SeedMatchAsync(context, MatchStatus.InProgress, race: 5);
        match.Player1ActualRacks = 99;
        match.Player2ActualRacks = 88;
        match.Player1Score = 99;
        match.Player2Score = 88;
        await context.SaveChangesAsync();
        var service = CreateService(context);

        var result = await service.RecordRackAsync(match.Id, match.Player1Id!.Value, match.Version, match.Player2Id);

        Assert.True(result.Success);
        Assert.Equal(1, match.Player1ActualRacks);
        Assert.Equal(0, match.Player2ActualRacks);
        Assert.Equal(1, match.Player1Score);
        Assert.Equal(0, match.Player2Score);
        Assert.Equal(match.Player2Id, (await context.MatchRacks.SingleAsync()).BreakerEntrantId);
    }

    [Fact]
    public async Task StartAsync_recomputes_handicap_when_previous_snapshot_was_zero()
    {
        using var context = CreateContext();
        var match = await SeedMatchAsync(context, MatchStatus.Scheduled, race: 5, player1Tier: 1, player2Tier: 3, handicap: 2);
        match.HandicapSnapshotApplied = true;
        match.Player1HandicapRacks = 0;
        match.Player2HandicapRacks = 0;
        await context.SaveChangesAsync();
        var service = CreateService(context);

        var result = await service.StartAsync(match.Id, match.Version);

        Assert.True(result.Success);
        Assert.Equal(2, match.Player2HandicapRacks);
        Assert.Equal(2, match.Player2Score);
    }

    [Fact]
    public async Task StartAsync_does_not_apply_handicap_when_stage_disables_the_matrix()
    {
        using var context = CreateContext();
        var match = await SeedMatchAsync(
            context,
            MatchStatus.Scheduled,
            race: 5,
            player1Tier: 1,
            player2Tier: 3,
            handicap: 2,
            useHandicapMatrix: false);
        var service = CreateService(context);

        var result = await service.StartAsync(match.Id, match.Version);

        Assert.True(result.Success);
        Assert.Equal(0, match.Player1HandicapRacks);
        Assert.Equal(0, match.Player2HandicapRacks);
        Assert.Equal(0, match.Player2Score);
        Assert.True(match.HandicapSnapshotApplied);
    }

    [Fact]
    public async Task RecordRackAsync_uses_actual_racks_and_finishes_with_official_handicap_score()
    {
        using var context = CreateContext();
        var match = await SeedMatchAsync(context, MatchStatus.InProgress, race: 5, player1Tier: 1, player2Tier: 3, handicap: 2);
        var service = CreateService(context);

        for (var index = 0; index < 4; index++)
        {
            var result = await service.RecordRackAsync(match.Id, match.Player1Id!.Value, match.Version, match.Player1Id);
            Assert.True(result.Success);
        }

        MatchControlResult? finalResult = null;
        for (var index = 0; index < 3; index++)
        {
            finalResult = await service.RecordRackAsync(match.Id, match.Player2Id!.Value, match.Version, match.Player1Id);
            Assert.True(finalResult.Success);
        }

        Assert.NotNull(finalResult);
        Assert.True(finalResult.MatchEnded);
        Assert.Equal(MatchStatus.AwaitingConfirmation, match.Status);
        Assert.Equal(4, match.Player1ActualRacks);
        Assert.Equal(3, match.Player2ActualRacks);
        Assert.Equal(4, match.Player1Score);
        Assert.Equal(5, match.Player2Score);
        Assert.Equal(match.Player2Id, match.WinnerId);
        Assert.Equal(7, await context.MatchRacks.CountAsync(rack => !rack.IsVoided));
    }

    [Fact]
    public async Task UndoLastRackAsync_soft_voids_the_rack_and_reopens_pending_result()
    {
        using var context = CreateContext();
        var match = await SeedMatchAsync(context, MatchStatus.InProgress, race: 1);
        var service = CreateService(context);
        var recorded = await service.RecordRackAsync(match.Id, match.Player1Id!.Value, match.Version, match.Player1Id);
        Assert.True(recorded.MatchEnded);

        var result = await service.UndoLastRackAsync(match.Id, "Ghi nhầm bên thắng", match.Version);

        Assert.True(result.Success);
        Assert.Equal(MatchStatus.InProgress, match.Status);
        Assert.Equal(0, match.Player1ActualRacks);
        Assert.Equal(0, match.Player1Score);
        Assert.Null(match.WinnerId);
        var rack = await context.MatchRacks.SingleAsync();
        Assert.True(rack.IsVoided);
        Assert.Equal("Ghi nhầm bên thắng", rack.VoidReason);
    }

    [Fact]
    public async Task RecordRackAsync_applies_win_by_two_with_max_race_cap()
    {
        using var context = CreateContext();
        var match = await SeedMatchAsync(context, MatchStatus.InProgress, race: 3, winByTwo: true, maxRace: 5);
        var service = CreateService(context);

        var winners = new[]
        {
            match.Player1Id!.Value, match.Player2Id!.Value,
            match.Player1Id.Value, match.Player2Id.Value,
            match.Player1Id.Value, match.Player2Id.Value,
            match.Player1Id.Value, match.Player2Id.Value
        };
        foreach (var winner in winners)
        {
            var result = await service.RecordRackAsync(match.Id, winner, match.Version, match.Player1Id);
            Assert.True(result.Success);
            Assert.Equal(MatchStatus.InProgress, match.Status);
        }

        var finalResult = await service.RecordRackAsync(match.Id, match.Player1Id.Value, match.Version, match.Player1Id);

        Assert.True(finalResult.MatchEnded);
        Assert.Equal(5, match.Player1Score);
        Assert.Equal(4, match.Player2Score);
        Assert.Equal(match.Player1Id, match.WinnerId);
    }

    [Fact]
    public async Task WalkoverAsync_completes_match_and_writes_audit()
    {
        using var context = CreateContext();
        var match = await SeedMatchAsync(context, MatchStatus.Scheduled);
        var service = CreateService(context);

        var result = await service.WalkoverAsync(match.Id, match.Player2Id!.Value, match.Version);

        Assert.True(result.Success);
        Assert.True(result.MatchEnded);
        Assert.Equal(MatchStatus.Walkover, match.Status);
        Assert.Equal(match.Player2Id, match.WinnerId);
        Assert.NotNull(match.CompletedAtUtc);
        Assert.Contains(await context.AuditLogs.ToListAsync(), audit => audit.Action == "MatchWalkover");
    }

    [Fact]
    public async Task ConfirmAsync_only_confirms_a_completed_match_and_applies_rating_once()
    {
        using var context = CreateContext();
        var match = await SeedMatchAsync(context, MatchStatus.AwaitingConfirmation, race: 3);
        match.Player1ActualRacks = 3;
        match.Player1Score = 3;
        match.WinnerId = match.Player1Id;
        match.RaceTo = 3;
        match.MaxRace = 3;
        match.HandicapSnapshotApplied = true;
        await context.SaveChangesAsync();
        var ratingService = new RecordingRatingService();
        var service = CreateService(context, ratingService);

        var result = await service.ConfirmAsync(match.Id, match.Version);

        Assert.True(result.Success);
        Assert.Equal(MatchStatus.Confirmed, match.Status);
        Assert.Equal(1, ratingService.CalculateCalls);
        Assert.Contains(await context.AuditLogs.ToListAsync(), audit => audit.Action == "MatchConfirmed");
    }

    [Fact]
    public async Task ConfirmAsync_AutoAdvancesOpponentThroughResolvedByePath()
    {
        using var context = CreateContext();
        var source = await SeedMatchAsync(context, MatchStatus.AwaitingConfirmation, race: 3);
        source.Player1Score = 3;
        source.Player1ActualRacks = 3;
        source.WinnerId = source.Player1Id;
        source.HandicapSnapshotApplied = true;
        var thirdEntrant = new TournamentEntrant { Id = 3, TournamentId = source.TournamentId };
        var dependent = new Match
        {
            Id = 3,
            TournamentId = source.TournamentId,
            StageId = source.StageId,
            Status = MatchStatus.Scheduled,
            Version = 1
        };
        var byeSource = new Match
        {
            Id = 2,
            TournamentId = source.TournamentId,
            StageId = source.StageId,
            Player1Id = thirdEntrant.Id,
            WinnerId = thirdEntrant.Id,
            Status = MatchStatus.Walkover,
            NextLoserMatchId = dependent.Id,
            IsNextLoserMatchPlayer1 = true,
            Version = 1
        };
        source.NextLoserMatchId = dependent.Id;
        source.IsNextLoserMatchPlayer1 = false;
        context.AddRange(thirdEntrant, byeSource, dependent);
        await context.SaveChangesAsync();
        var service = CreateService(context);

        var result = await service.ConfirmAsync(source.Id, source.Version);

        Assert.True(result.Success);
        Assert.Equal(MatchStatus.Walkover, dependent.Status);
        Assert.Equal(source.Player2Id, dependent.Player2Id);
        Assert.Equal(source.Player2Id, dependent.WinnerId);
        Assert.Contains(await context.AuditLogs.ToListAsync(), audit => audit.Action == "MatchAutoWalkover");
    }

    [Fact]
    public async Task ReopenAsync_reverts_latest_rating_and_writes_reason_in_the_same_command()
    {
        using var context = CreateContext();
        var match = await SeedMatchAsync(context, MatchStatus.Confirmed, race: 3);
        match.WinnerId = match.Player1Id;
        match.CompletedAtUtc = DateTime.UtcNow;
        await context.SaveChangesAsync();
        var ratingService = new RecordingRatingService
        {
            RevertResult = new RatingRevertResult(true, HasTransactions: true)
        };
        var service = CreateService(context, ratingService);

        var result = await service.ReopenAsync(match.Id, "Trọng tài nhập nhầm kết quả", match.Version);

        Assert.True(result.Success);
        Assert.Equal(MatchStatus.InProgress, match.Status);
        Assert.Null(match.WinnerId);
        Assert.Null(match.CompletedAtUtc);
        Assert.Equal(1, ratingService.RevertCalls);
        var audit = await context.AuditLogs.SingleAsync(candidate => candidate.Action == "MatchReopened");
        Assert.Equal("Trọng tài nhập nhầm kết quả", audit.Reason);
    }

    [Fact]
    public async Task ReopenAsync_keeps_the_confirmed_result_when_historical_rating_is_locked()
    {
        using var context = CreateContext();
        var match = await SeedMatchAsync(context, MatchStatus.Confirmed, race: 3);
        match.WinnerId = match.Player1Id;
        await context.SaveChangesAsync();
        var ratingService = new RecordingRatingService
        {
            RevertResult = new RatingRevertResult(false, "Đã có trận rating phát sinh sau.", HasTransactions: true)
        };
        var service = CreateService(context, ratingService);

        var result = await service.ReopenAsync(match.Id, "Sửa kết quả", match.Version);

        Assert.False(result.Success);
        Assert.Equal(MatchStatus.Confirmed, match.Status);
        Assert.Equal(match.Player1Id, match.WinnerId);
        Assert.DoesNotContain(await context.AuditLogs.ToListAsync(), audit => audit.Action == "MatchReopened");
    }

    [Fact]
    public async Task ConfirmAsync_rolls_back_match_and_audit_when_rating_fails()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var context = new AppDbContext(options);
        await context.Database.EnsureCreatedAsync();
        var match = await SeedMatchAsync(context, MatchStatus.AwaitingConfirmation, race: 3);
        match.Player1ActualRacks = 3;
        match.Player1Score = 3;
        match.WinnerId = match.Player1Id;
        match.RaceTo = 3;
        match.MaxRace = 3;
        match.HandicapSnapshotApplied = true;
        await context.SaveChangesAsync();
        var originalVersion = match.Version;
        var service = CreateService(context, new ThrowingRatingService());

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ConfirmAsync(match.Id, originalVersion));

        context.ChangeTracker.Clear();
        var persistedMatch = await context.Matches.SingleAsync(candidate => candidate.Id == match.Id);
        Assert.Equal(MatchStatus.AwaitingConfirmation, persistedMatch.Status);
        Assert.Equal(originalVersion, persistedMatch.Version);
        Assert.Empty(await context.AuditLogs.ToListAsync());
    }

    private static AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    private static MatchControlService CreateService(AppDbContext context, IRatingService? ratingService = null) =>
        new(
            context,
            ratingService ?? new RecordingRatingService(),
            new MatchRulesSnapshotService(context),
            new HttpContextAccessor());

    private static async Task<Match> SeedMatchAsync(
        AppDbContext context,
        MatchStatus status,
        int race = 3,
        int player1Tier = 1,
        int player2Tier = 1,
        int handicap = 0,
        bool winByTwo = false,
        int? maxRace = null,
        bool useHandicapMatrix = true)
    {
        var tournament = new Tournament
        {
            Id = 1,
            Name = "Test tournament",
            Slug = Guid.NewGuid().ToString("N"),
            GameType = PoolGameType.Pool9,
            Format = TournamentFormat.Singles
        };
        var stage = new TournamentStage
        {
            Id = 1,
            TournamentId = tournament.Id,
            Name = "Main",
            Sequence = 1,
            Type = StageType.SingleElimination,
            Race = race,
            WinByTwo = winByTwo,
            MaxRace = maxRace,
            UseTournamentHandicapMatrix = useHandicapMatrix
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
            Status = status,
            Version = 1,
            RaceTo = race,
            MaxRace = maxRace ?? race,
            RulesSnapshotVersion = string.Empty
        };

        context.AddRange(tournament, stage, player1, player2, match);
        if (handicap > 0)
        {
            context.TierHandicapRules.Add(new TierHandicapRule
            {
                Id = 1,
                TournamentId = tournament.Id,
                StrongerTier = Math.Min(player1Tier, player2Tier),
                WeakerTier = Math.Max(player1Tier, player2Tier),
                HandicapRacks = handicap
            });
        }
        await context.SaveChangesAsync();
        return match;
    }

    private sealed class RecordingRatingService : IRatingService
    {
        public int CalculateCalls { get; private set; }
        public int RevertCalls { get; private set; }
        public RatingRevertResult RevertResult { get; set; } = new(true);

        public Task CalculateAndApplyRatingAsync(int matchId)
        {
            CalculateCalls++;
            return Task.CompletedTask;
        }

        public Task<RatingRevertResult> PrepareRevertLatestAsync(int matchId)
        {
            RevertCalls++;
            return Task.FromResult(RevertResult);
        }

        public Task RebuildAllFromHistoryAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class ThrowingRatingService : IRatingService
    {
        public Task CalculateAndApplyRatingAsync(int matchId) =>
            throw new InvalidOperationException("Injected rating failure");

        public Task<RatingRevertResult> PrepareRevertLatestAsync(int matchId) =>
            Task.FromResult(new RatingRevertResult(true));

        public Task RebuildAllFromHistoryAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}

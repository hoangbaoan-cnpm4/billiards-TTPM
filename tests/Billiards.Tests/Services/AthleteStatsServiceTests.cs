using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Billiards.Web.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Billiards.Tests.Services;

public sealed class AthleteStatsServiceTests
{
    [Fact]
    public async Task GetStatsAsync_WithNoMatches_ReturnsZeroStats()
    {
        await using var database = await TestDatabase.CreateAsync();
        var athlete = CreateAthlete("No matches");
        database.Context.Athletes.Add(athlete);
        await database.Context.SaveChangesAsync();

        var stats = await new AthleteStatsService(database.Context).GetStatsAsync(athlete.Id);

        Assert.NotNull(stats);
        Assert.Equal(0, stats.TotalMatches);
        Assert.Equal(0, stats.WinRatePct);
    }

    [Fact]
    public async Task GetStatsAsync_WinRateCalculatedCorrectly()
    {
        await using var database = await TestDatabase.CreateAsync();
        var setup = await SeedPlayersAsync(database.Context, 2);
        for (var index = 0; index < 4; index++)
            await AddMatchAsync(database.Context, setup, 0, 1, index < 3 ? 0 : 1, MatchStatus.Confirmed, 5, 3);

        var stats = await new AthleteStatsService(database.Context).GetStatsAsync(setup.Athletes[0].Id);

        Assert.NotNull(stats);
        Assert.Equal(4, stats.TotalMatches);
        Assert.Equal(3, stats.TotalWins);
        Assert.Equal(1, stats.TotalLosses);
        Assert.Equal(75, stats.WinRatePct);
    }

    [Fact]
    public async Task GetStatsAsync_AvgActualRacksExcludesHandicap()
    {
        await using var database = await TestDatabase.CreateAsync();
        var setup = await SeedPlayersAsync(database.Context, 2);
        await AddMatchAsync(database.Context, setup, 0, 1, 0, MatchStatus.Confirmed, 5, 3);

        var stats = await new AthleteStatsService(database.Context).GetStatsAsync(setup.Athletes[0].Id);

        Assert.NotNull(stats);
        Assert.Equal(5, stats.AvgActualRacksWon);
        Assert.Equal(3, stats.AvgActualRacksLost);
    }

    [Fact]
    public async Task GetStatsAsync_HeadToHeadTop5ByTotalMatches()
    {
        await using var database = await TestDatabase.CreateAsync();
        var setup = await SeedPlayersAsync(database.Context, 7);
        for (var opponentIndex = 1; opponentIndex <= 6; opponentIndex++)
        {
            for (var matchIndex = 0; matchIndex < opponentIndex; matchIndex++)
                await AddMatchAsync(database.Context, setup, 0, opponentIndex, 0, MatchStatus.Confirmed, 3, 1);
        }

        var stats = await new AthleteStatsService(database.Context).GetStatsAsync(setup.Athletes[0].Id);

        Assert.NotNull(stats);
        Assert.Equal(5, stats.HeadToHead.Count);
        Assert.DoesNotContain(stats.HeadToHead, entry => entry.OpponentAthleteId == setup.Athletes[1].Id);
        Assert.Equal(6, stats.HeadToHead[0].WinsVs + stats.HeadToHead[0].LossesVs);
    }

    [Fact]
    public async Task GetStatsAsync_RatingHistoryChronologicalOrder()
    {
        await using var database = await TestDatabase.CreateAsync();
        var setup = await SeedPlayersAsync(database.Context, 2);
        var olderMatch = await AddMatchAsync(database.Context, setup, 0, 1, 0, MatchStatus.Confirmed, 3, 1);
        var newerMatch = await AddMatchAsync(database.Context, setup, 0, 1, 0, MatchStatus.Confirmed, 3, 2);
        var olderDate = DateTime.UtcNow.AddDays(-2);
        var newerDate = DateTime.UtcNow.AddDays(-1);
        database.Context.RatingTransactions.AddRange(
            CreateRating(setup.Athletes[0], olderMatch, olderDate, 10),
            CreateRating(setup.Athletes[0], newerMatch, newerDate, 12));
        await database.Context.SaveChangesAsync();

        var stats = await new AthleteStatsService(database.Context).GetStatsAsync(setup.Athletes[0].Id);

        Assert.NotNull(stats);
        Assert.Equal(2, stats.RatingHistory.Count);
        Assert.True(stats.RatingHistory[0].MatchDate < stats.RatingHistory[1].MatchDate);
    }

    [Fact]
    public async Task GetStatsAsync_MergedAthlete_ReturnsNull()
    {
        await using var database = await TestDatabase.CreateAsync();
        var athlete = CreateAthlete("Merged");
        athlete.IsMerged = true;
        database.Context.Athletes.Add(athlete);
        await database.Context.SaveChangesAsync();

        var stats = await new AthleteStatsService(database.Context).GetStatsAsync(athlete.Id);

        Assert.Null(stats);
    }

    [Fact]
    public async Task GetStatsAsync_WalkoverNotCountedInRacks()
    {
        await using var database = await TestDatabase.CreateAsync();
        var setup = await SeedPlayersAsync(database.Context, 2);
        await AddMatchAsync(database.Context, setup, 0, 1, 0, MatchStatus.Walkover, 9, 7);

        var stats = await new AthleteStatsService(database.Context).GetStatsAsync(setup.Athletes[0].Id);

        Assert.NotNull(stats);
        Assert.Equal(1, stats.TotalWalkovers);
        Assert.Equal(0, stats.AvgActualRacksWon);
        Assert.Equal(0, stats.AvgActualRacksLost);
    }

    [Fact]
    public async Task GetStatsAsync_DrawDoesNotCountAsLoss()
    {
        await using var database = await TestDatabase.CreateAsync();
        var setup = await SeedPlayersAsync(database.Context, 2);
        await AddMatchAsync(database.Context, setup, 0, 1, null, MatchStatus.Confirmed, 4, 4);

        var stats = await new AthleteStatsService(database.Context).GetStatsAsync(setup.Athletes[0].Id);

        Assert.NotNull(stats);
        Assert.Equal(1, stats.TotalMatches);
        Assert.Equal(0, stats.TotalWins);
        Assert.Equal(0, stats.TotalLosses);
        Assert.Equal(0, stats.HeadToHead[0].WinsVs);
        Assert.Equal(0, stats.HeadToHead[0].LossesVs);
    }

    private static Athlete CreateAthlete(string name) => new()
    {
        DisplayName = name,
        NormalizedName = name.ToLowerInvariant(),
        SearchName = name.ToLowerInvariant(),
        InternalNameKey = Guid.NewGuid().ToString("N")
    };

    private static async Task<PlayerSetup> SeedPlayersAsync(AppDbContext context, int playerCount)
    {
        var tournament = new Tournament
        {
            Name = "Stats tournament",
            Slug = Guid.NewGuid().ToString("N"),
            GameType = PoolGameType.Pool9,
            RegistrationOpenAtUtc = DateTime.UtcNow.AddDays(-2),
            RegistrationCloseAtUtc = DateTime.UtcNow.AddDays(-1),
            ExpectedStartDate = DateTime.UtcNow
        };
        var stage = new TournamentStage
        {
            Tournament = tournament,
            Name = "Main",
            Sequence = 1,
            Type = StageType.SingleElimination,
            Race = 5
        };
        var athletes = Enumerable.Range(0, playerCount)
            .Select(index => CreateAthlete($"Player {index}"))
            .ToList();
        var entrants = athletes.Select(athlete =>
        {
            var entrant = new TournamentEntrant { Tournament = tournament };
            entrant.Members.Add(new TournamentEntrantMember { Athlete = athlete });
            return entrant;
        }).ToList();
        context.AddRange(tournament, stage);
        context.TournamentEntrants.AddRange(entrants);
        await context.SaveChangesAsync();
        return new PlayerSetup(tournament, stage, athletes, entrants);
    }

    private static async Task<Match> AddMatchAsync(
        AppDbContext context,
        PlayerSetup setup,
        int player1Index,
        int player2Index,
        int? winnerIndex,
        MatchStatus status,
        int player1Racks,
        int player2Racks)
    {
        var match = new Match
        {
            TournamentId = setup.Tournament.Id,
            StageId = setup.Stage.Id,
            Player1Id = setup.Entrants[player1Index].Id,
            Player2Id = setup.Entrants[player2Index].Id,
            WinnerId = winnerIndex.HasValue ? setup.Entrants[winnerIndex.Value].Id : null,
            Status = status,
            Player1ActualRacks = player1Racks,
            Player2ActualRacks = player2Racks,
            Player1Score = player1Racks,
            Player2Score = player2Racks,
            RaceTo = 5,
            MaxRace = Math.Max(5, Math.Max(player1Racks, player2Racks)),
            CompletedAtUtc = DateTime.UtcNow,
            Version = 1
        };
        context.Matches.Add(match);
        await context.SaveChangesAsync();
        return match;
    }

    private static RatingTransaction CreateRating(Athlete athlete, Match match, DateTime createdAt, int delta) => new()
    {
        AthleteId = athlete.Id,
        MatchId = match.Id,
        RatingBefore = 1000,
        Delta = delta,
        RatingAfter = 1000 + delta,
        RacksWon = 3,
        OpponentRacksWon = 1,
        KFactor = 32,
        CreatedAtUtc = createdAt
    };

    private sealed record PlayerSetup(
        Tournament Tournament,
        TournamentStage Stage,
        List<Athlete> Athletes,
        List<TournamentEntrant> Entrants);

    private sealed class TestDatabase : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        public AppDbContext Context { get; }

        private TestDatabase(SqliteConnection connection, AppDbContext context)
        {
            _connection = connection;
            Context = context;
        }

        public static async Task<TestDatabase> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
            var context = new AppDbContext(options);
            await context.Database.EnsureCreatedAsync();
            return new TestDatabase(connection, context);
        }

        public async ValueTask DisposeAsync()
        {
            await Context.DisposeAsync();
            await _connection.DisposeAsync();
        }
    }
}

using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Billiards.Tests.Services;

public sealed class AnalyticsServiceTests
{
    [Fact]
    public async Task GetDashboardDataAsync_TournamentsByMonth_Has12Buckets()
    {
        await using var database = await TestDatabase.CreateAsync();

        var result = await new AnalyticsService(database.Context).GetDashboardDataAsync();

        Assert.Equal(12, result.TournamentsByMonth.Count);
    }

    [Fact]
    public async Task GetDashboardDataAsync_TopAthletes_LimitedTo10()
    {
        await using var database = await TestDatabase.CreateAsync();
        for (var index = 0; index < 15; index++)
            database.Context.Athletes.Add(CreateAthlete($"Athlete {index}", 1000 + index));
        await database.Context.SaveChangesAsync();

        var result = await new AnalyticsService(database.Context).GetDashboardDataAsync();

        Assert.Equal(10, result.TopAthletesByRating.Count);
        Assert.Equal(Enumerable.Range(1, 10), result.TopAthletesByRating.Select(entry => entry.Rank));
    }

    [Fact]
    public async Task GetDashboardDataAsync_WinRateDistribution_BucketsNotNegative()
    {
        await using var database = await TestDatabase.CreateAsync();

        var result = await new AnalyticsService(database.Context).GetDashboardDataAsync();
        var distribution = result.WinRateDistribution;

        Assert.All(
            new[] { distribution.Under30, distribution.Under50, distribution.Under70, distribution.Above70 },
            count => Assert.True(count >= 0));
    }

    [Fact]
    public async Task GetDashboardDataAsync_RecentActivity_OrderedByDateDescending()
    {
        await using var database = await TestDatabase.CreateAsync();
        var origin = DateTime.UtcNow.AddHours(-1);
        for (var index = 0; index < 12; index++)
        {
            database.Context.AuditLogs.Add(new AuditLog
            {
                Action = $"Action-{index}",
                EntityType = "Test",
                EntityId = index.ToString(),
                CreatedAtUtc = origin.AddMinutes(index)
            });
        }
        await database.Context.SaveChangesAsync();

        var result = await new AnalyticsService(database.Context).GetDashboardDataAsync();

        Assert.Equal(10, result.RecentActivity.Count);
        Assert.Equal(
            result.RecentActivity.OrderByDescending(entry => entry.OccurredAt).Select(entry => entry.OccurredAt),
            result.RecentActivity.Select(entry => entry.OccurredAt));
        Assert.Equal("Action-11", result.RecentActivity[0].Action);
    }

    private static Athlete CreateAthlete(string name, int rating) => new()
    {
        DisplayName = name,
        NormalizedName = name.ToLowerInvariant(),
        SearchName = name.ToLowerInvariant(),
        InternalNameKey = Guid.NewGuid().ToString("N"),
        GlobalRating = rating
    };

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

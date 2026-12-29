using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Billiards.Web.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace Billiards.Tests.Services;

public sealed class TournamentArchiveServiceTests
{
    [Fact]
    public async Task ArchiveAsync_DraftTournament_Succeeds()
    {
        await using var database = await TestDatabase.CreateAsync();
        var tournament = await SeedTournamentAsync(database.Context, TournamentStatus.Draft);

        var result = await CreateService(database.Context).ArchiveAsync(tournament.Id, "admin-id");

        Assert.True(result.Success);
        Assert.NotNull(tournament.DeletedAtUtc);
        Assert.Equal("admin-id", tournament.DeletedByUserId);
        Assert.Equal(TournamentStatus.Archived, tournament.Status);
        Assert.Equal(TournamentStatus.Draft, tournament.StatusBeforeArchive);
    }

    [Fact]
    public async Task ArchiveAsync_InProgressTournament_ReturnsFailure()
    {
        await using var database = await TestDatabase.CreateAsync();
        var tournament = await SeedTournamentAsync(database.Context, TournamentStatus.InProgress);

        var result = await CreateService(database.Context).ArchiveAsync(tournament.Id, "admin-id");

        Assert.False(result.Success);
        Assert.Null(tournament.DeletedAtUtc);
    }

    [Fact]
    public async Task ArchiveAsync_TournamentWithActiveMatches_ReturnsFailure()
    {
        await using var database = await TestDatabase.CreateAsync();
        var tournament = await SeedTournamentAsync(database.Context, TournamentStatus.Draft);
        await SeedMatchAsync(database.Context, tournament, MatchStatus.InProgress);

        var result = await CreateService(database.Context).ArchiveAsync(tournament.Id, "admin-id");

        Assert.False(result.Success);
        Assert.Contains("chưa hoàn thành", result.ErrorMessage);
        Assert.Null(tournament.DeletedAtUtc);
    }

    [Fact]
    public async Task GetArchivedAsync_ReturnsOnlyArchivedTournaments()
    {
        await using var database = await TestDatabase.CreateAsync();
        var active = await SeedTournamentAsync(database.Context, TournamentStatus.Draft);
        var archived = await SeedTournamentAsync(database.Context, TournamentStatus.Archived);
        archived.DeletedAtUtc = DateTime.UtcNow;
        archived.DeletedByUserId = "admin-id";
        await database.Context.SaveChangesAsync();

        var results = await CreateService(database.Context).GetArchivedAsync();

        Assert.Single(results);
        Assert.Equal(archived.Id, results[0].Id);
        Assert.DoesNotContain(results, tournament => tournament.Id == active.Id);
    }

    [Fact]
    public async Task RestoreAsync_ArchivedTournament_ClearsDeletedAtUtcAndStatusDraft()
    {
        await using var database = await TestDatabase.CreateAsync();
        var tournament = await SeedTournamentAsync(database.Context, TournamentStatus.Archived);
        tournament.DeletedAtUtc = DateTime.UtcNow;
        tournament.DeletedByUserId = "admin-id";
        await database.Context.SaveChangesAsync();

        var result = await CreateService(database.Context).RestoreAsync(tournament.Id, "admin-id");

        Assert.True(result.Success);
        Assert.Null(tournament.DeletedAtUtc);
        Assert.Null(tournament.DeletedByUserId);
        Assert.Equal(TournamentStatus.Draft, tournament.Status);
    }

    [Fact]
    public async Task NormalQuery_DoesNotReturnArchivedTournaments()
    {
        await using var database = await TestDatabase.CreateAsync();
        var active = await SeedTournamentAsync(database.Context, TournamentStatus.Draft);
        var archived = await SeedTournamentAsync(database.Context, TournamentStatus.Archived);
        archived.DeletedAtUtc = DateTime.UtcNow;
        await database.Context.SaveChangesAsync();

        database.Context.ChangeTracker.Clear();
        var results = await database.Context.Tournaments.ToListAsync();

        Assert.Single(results);
        Assert.Equal(active.Id, results[0].Id);
    }

    [Fact]
    public async Task ArchiveAsync_WhenAuditFails_RollsBackArchiveState()
    {
        await using var database = await TestDatabase.CreateAsync();
        var tournament = await SeedTournamentAsync(database.Context, TournamentStatus.Draft);
        var audit = new Mock<IAuditLogService>();
        audit.Setup(service => service.LogAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string?>()))
            .ThrowsAsync(new InvalidOperationException("Injected audit failure"));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateService(database.Context, audit.Object).ArchiveAsync(tournament.Id, "admin-id"));

        var persisted = await database.Context.Tournaments
            .IgnoreQueryFilters()
            .SingleAsync(candidate => candidate.Id == tournament.Id);
        Assert.Equal(TournamentStatus.Draft, persisted.Status);
        Assert.Null(persisted.StatusBeforeArchive);
        Assert.Null(persisted.DeletedAtUtc);
        Assert.Null(persisted.DeletedByUserId);
    }

    [Fact]
    public async Task RestoreAsync_CompletedTournament_RestoresCompletedStatus()
    {
        await using var database = await TestDatabase.CreateAsync();
        var tournament = await SeedTournamentAsync(database.Context, TournamentStatus.Completed);
        var service = CreateService(database.Context);
        Assert.True((await service.ArchiveAsync(tournament.Id, "admin-id")).Success);

        var result = await service.RestoreAsync(tournament.Id, "admin-id");

        Assert.True(result.Success);
        Assert.Equal(TournamentStatus.Completed, tournament.Status);
        Assert.Null(tournament.StatusBeforeArchive);
        Assert.Null(tournament.DeletedAtUtc);
    }

    private static TournamentArchiveService CreateService(
        AppDbContext context,
        IAuditLogService? auditLogService = null)
    {
        if (auditLogService is not null)
            return new TournamentArchiveService(context, auditLogService);

        var audit = new Mock<IAuditLogService>();
        audit.Setup(service => service.LogAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string?>()))
            .Returns(Task.CompletedTask);
        return new TournamentArchiveService(context, audit.Object);
    }

    private static async Task<Tournament> SeedTournamentAsync(AppDbContext context, TournamentStatus status)
    {
        var tournament = new Tournament
        {
            Name = $"Tournament {Guid.NewGuid():N}",
            Slug = Guid.NewGuid().ToString("N"),
            GameType = PoolGameType.Pool9,
            Status = status,
            RegistrationOpenAtUtc = DateTime.UtcNow.AddDays(-2),
            RegistrationCloseAtUtc = DateTime.UtcNow.AddDays(-1)
        };
        context.Tournaments.Add(tournament);
        await context.SaveChangesAsync();
        return tournament;
    }

    private static async Task SeedMatchAsync(AppDbContext context, Tournament tournament, MatchStatus status)
    {
        var stage = new TournamentStage
        {
            TournamentId = tournament.Id,
            Name = "Main",
            Sequence = 1,
            Type = StageType.SingleElimination,
            Race = 3
        };
        context.TournamentStages.Add(stage);
        await context.SaveChangesAsync();
        context.Matches.Add(new Billiards.Web.Domain.Entities.Match
        {
            TournamentId = tournament.Id,
            StageId = stage.Id,
            Status = status,
            RaceTo = 3,
            MaxRace = 3,
            Version = 1
        });
        await context.SaveChangesAsync();
    }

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

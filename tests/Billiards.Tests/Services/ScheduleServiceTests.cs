using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Billiards.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace Billiards.Tests.Services;

public class ScheduleServiceTests
{
    [Fact]
    public async Task ValidateAsync_DetectsTableAndParticipantOverlaps()
    {
        await using var context = CreateContext();
        SeedSchedule(context);
        var service = new ScheduleService(context);
        var start = new DateTime(2026, 8, 10, 2, 0, 0, DateTimeKind.Utc);

        var conflicts = await service.ValidateAsync(1, new[]
        {
            new MatchScheduleUpdate(1, start, "Bàn 1"),
            new MatchScheduleUpdate(2, start.AddMinutes(30), " bàn 1 "),
            new MatchScheduleUpdate(3, start.AddMinutes(15), "Bàn 2")
        });

        Assert.Contains(conflicts, conflict => conflict.Code == "TABLE_OVERLAP" && conflict.OtherMatchId == 2);
        Assert.Contains(conflicts, conflict => conflict.Code == "PARTICIPANT_OVERLAP" && conflict.OtherMatchId == 3);
    }

    [Fact]
    public async Task ValidateAsync_DetectsKnockoutDependencyScheduledTooEarly()
    {
        await using var context = CreateContext();
        SeedSchedule(context);
        var source = await context.Matches.SingleAsync(match => match.Id == 1);
        source.NextMatchId = 2;
        await context.SaveChangesAsync();
        var service = new ScheduleService(context);
        var start = new DateTime(2026, 8, 10, 2, 0, 0, DateTimeKind.Utc);

        var conflicts = await service.ValidateAsync(1, new[]
        {
            new MatchScheduleUpdate(1, start, "Bàn 1"),
            new MatchScheduleUpdate(2, start.AddMinutes(30), "Bàn 2")
        });

        Assert.Contains(conflicts, conflict => conflict.Code == "DEPENDENCY_ORDER");
    }

    [Fact]
    public async Task ApplyAsync_DoesNotPersistWhenAnyConflictExists()
    {
        await using var context = CreateContext();
        SeedSchedule(context);
        var service = new ScheduleService(context);
        var start = new DateTime(2026, 8, 10, 2, 0, 0, DateTimeKind.Utc);

        var conflicts = await service.ApplyAsync(1, new[]
        {
            new MatchScheduleUpdate(1, start, "Bàn 1"),
            new MatchScheduleUpdate(2, start.AddMinutes(30), "Bàn 1")
        });

        Assert.NotEmpty(conflicts);
        Assert.All(await context.Matches.ToListAsync(), match => Assert.Null(match.ScheduledTimeUtc));
    }

    [Fact]
    public async Task ApplyAsync_AllowsAdjacentSlotsAndPersistsNormalizedTableName()
    {
        await using var context = CreateContext();
        SeedSchedule(context);
        var service = new ScheduleService(context);
        var start = new DateTime(2026, 8, 10, 2, 0, 0, DateTimeKind.Utc);

        var conflicts = await service.ApplyAsync(1, new[]
        {
            new MatchScheduleUpdate(1, start, "  Bàn 1  "),
            new MatchScheduleUpdate(2, start.AddMinutes(60), "Bàn 1")
        });

        Assert.Empty(conflicts);
        var firstMatch = await context.Matches.SingleAsync(match => match.Id == 1);
        Assert.Equal(start, firstMatch.ScheduledTimeUtc);
        Assert.Equal("Bàn 1", firstMatch.TableName);
    }

    private static AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    private static void SeedSchedule(AppDbContext context)
    {
        var tournament = new Tournament { Id = 1, Name = "Test", Slug = "test" };
        var stage = new TournamentStage
        {
            Id = 1,
            TournamentId = tournament.Id,
            Tournament = tournament,
            Name = "Stage",
            Race = 5,
            ExpectedMatchDurationMinutes = 60
        };
        var entrants = Enumerable.Range(1, 6)
            .Select(id => new TournamentEntrant { Id = id, TournamentId = tournament.Id, Tournament = tournament })
            .ToList();

        context.AddRange(tournament, stage);
        context.TournamentEntrants.AddRange(entrants);
        context.Matches.AddRange(
            Match(1, entrants[0], entrants[1]),
            Match(2, entrants[2], entrants[3]),
            Match(3, entrants[0], entrants[4]));
        context.SaveChanges();

        Match Match(int id, TournamentEntrant player1, TournamentEntrant player2) => new()
        {
            Id = id,
            TournamentId = tournament.Id,
            Tournament = tournament,
            StageId = stage.Id,
            Stage = stage,
            Player1Id = player1.Id,
            Player1 = player1,
            Player2Id = player2.Id,
            Player2 = player2,
            Status = MatchStatus.Scheduled
        };
    }
}

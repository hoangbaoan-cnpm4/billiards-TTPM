using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Billiards.Web.Pages.Management.Tournaments;
using Billiards.Web.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace Billiards.Tests.Pages;

public sealed class SchedulePageTests
{
    [Fact]
    public async Task AutoSchedule_DoesNotTreatSeparateByesAsSameParticipant()
    {
        await using var context = CreateContext();
        var tournament = new Tournament { Id = 1, Name = "Test", Slug = "test" };
        var stage = new TournamentStage
        {
            Id = 1,
            TournamentId = tournament.Id,
            Tournament = tournament,
            Name = "Round robin",
            Sequence = 1,
            Type = StageType.RoundRobin,
            Race = 5
        };
        var entrants = new[]
        {
            new TournamentEntrant { Id = 1, TournamentId = tournament.Id, Tournament = tournament },
            new TournamentEntrant { Id = 2, TournamentId = tournament.Id, Tournament = tournament }
        };
        context.AddRange(tournament, stage);
        context.AddRange(entrants);
        context.Matches.AddRange(
            ByeMatch(1, entrants[0]),
            ByeMatch(2, entrants[1]));
        await context.SaveChangesAsync();

        var page = new ScheduleModel(
            context,
            new ScheduleService(context),
            new TournamentTimeZone(TimeZoneInfo.Utc))
        {
            AutoStartDate = new DateTime(2026, 8, 10),
            AutoStartTime = new TimeSpan(9, 0, 0),
            TempData = new TempDataDictionary(
                new DefaultHttpContext(),
                Moq.Mock.Of<ITempDataProvider>())
        };

        await page.OnPostAutoScheduleAsync(tournament.Id);

        var scheduled = await context.Matches.OrderBy(match => match.Id).ToListAsync();
        Assert.NotNull(scheduled[0].ScheduledTimeUtc);
        Assert.Equal(scheduled[0].ScheduledTimeUtc, scheduled[1].ScheduledTimeUtc);

        Match ByeMatch(int id, TournamentEntrant player) => new()
        {
            Id = id,
            TournamentId = tournament.Id,
            Tournament = tournament,
            StageId = stage.Id,
            Stage = stage,
            Player1Id = player.Id,
            Player1 = player,
            Status = MatchStatus.Scheduled
        };
    }

    private static AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }
}

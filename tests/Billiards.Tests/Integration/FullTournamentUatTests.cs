using System.Security.Claims;
using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Billiards.Web.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Billiards.Tests.Integration;

public sealed class FullTournamentUatTests
{
    [Fact]
    public async Task SixteenPlayerTournament_CompletesGroupsHandicapRatingAndEightPlayerBracket()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, "uat-admin-id"),
                new Claim(ClaimTypes.Name, "uat-admin")
            ], "UAT"))
        };
        var accessor = new HttpContextAccessor { HttpContext = httpContext };
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var context = new AppDbContext(options, accessor);
        await context.Database.EnsureCreatedAsync();

        var tournament = new Tournament
        {
            Name = "UAT Pool 9 - 16 Players",
            Slug = $"uat-{Guid.NewGuid():N}",
            GameType = PoolGameType.Pool9,
            Format = TournamentFormat.Singles,
            IsRated = true,
            NumberOfTiers = 4,
            Status = TournamentStatus.InProgress,
            RegistrationOpenAtUtc = DateTime.UtcNow.AddDays(-10),
            RegistrationCloseAtUtc = DateTime.UtcNow.AddDays(-1)
        };
        var groupStage = new TournamentStage
        {
            Tournament = tournament,
            Name = "Vòng bảng",
            Sequence = 1,
            Type = StageType.GroupToSingleElimination,
            GroupCount = 4,
            ParticipantsToAdvancePerGroup = 2,
            Race = 5,
            MaxRace = 5,
            BreakRule = BreakRule.AlternateBreaks,
            UseTournamentHandicapMatrix = true
        };
        var knockoutStage = new TournamentStage
        {
            Tournament = tournament,
            Name = "Top 8",
            Sequence = 2,
            Type = StageType.SingleElimination,
            Race = 5,
            MaxRace = 5,
            BreakRule = BreakRule.AlternateBreaks,
            UseTournamentHandicapMatrix = true
        };
        context.AddRange(tournament, groupStage, knockoutStage);

        var entrants = new List<TournamentEntrant>();
        for (var tier = 1; tier <= 4; tier++)
        {
            for (var seed = 1; seed <= 4; seed++)
            {
                var athlete = new Athlete
                {
                    DisplayName = tier == 4 && seed == 4 ? "Nguyen Van A" : $"Cơ thủ T{tier}-{seed}",
                    NormalizedName = $"co thu t{tier}-{seed}",
                    SearchName = $"co thu t{tier}-{seed}",
                    InternalNameKey = Guid.NewGuid().ToString("N"),
                    GlobalRating = 1800 - tier * 150 - seed
                };
                var entrant = new TournamentEntrant
                {
                    Tournament = tournament,
                    FinalTier = tier,
                    ProposedTier = tier,
                    RatingSnapshot = athlete.GlobalRating,
                    RatedMatchCountSnapshot = athlete.RatedMatchCount
                };
                entrant.Members.Add(new TournamentEntrantMember { Athlete = athlete });
                entrants.Add(entrant);
            }
        }
        context.TournamentEntrants.AddRange(entrants);
        context.TierHandicapRules.AddRange(
            new TierHandicapRule { Tournament = tournament, StrongerTier = 1, WeakerTier = 2, HandicapRacks = 1 },
            new TierHandicapRule { Tournament = tournament, StrongerTier = 1, WeakerTier = 3, HandicapRacks = 2 },
            new TierHandicapRule { Tournament = tournament, StrongerTier = 1, WeakerTier = 4, HandicapRacks = 3 });
        await context.SaveChangesAsync();

        var standings = new StandingsService();
        var snapshots = new MatchRulesSnapshotService(context);
        var draw = new TournamentDrawService(context, snapshots, standings);
        var rating = new RatingService(context);
        var matchControl = new MatchControlService(context, rating, snapshots, accessor);

        var groups = await draw.GenerateGroupsAsync(groupStage.Id, 4, entrants);
        Assert.Equal(4, groups.Count);
        Assert.All(groups, group => Assert.Equal([1, 2, 3, 4],
            group.Members.Select(member => entrants.Single(entrant => entrant.Id == member.EntrantId).FinalTier!.Value).OrderBy(tier => tier)));

        var groupMatches = await draw.GenerateRoundRobinMatchesAsync(groupStage.Id);
        Assert.Equal(24, groupMatches.Count);

        var handicapMatch = groupMatches.First(match =>
        {
            var tiers = new[]
            {
                entrants.Single(entrant => entrant.Id == match.Player1Id).FinalTier,
                entrants.Single(entrant => entrant.Id == match.Player2Id).FinalTier
            };
            return tiers.Contains(1) && tiers.Contains(3);
        });
        var strongEntrantId = entrants.Single(entrant =>
            (entrant.Id == handicapMatch.Player1Id || entrant.Id == handicapMatch.Player2Id) && entrant.FinalTier == 1).Id;
        var weakEntrantId = entrants.Single(entrant =>
            (entrant.Id == handicapMatch.Player1Id || entrant.Id == handicapMatch.Player2Id) && entrant.FinalTier == 3).Id;

        await StartAsync(handicapMatch);
        Assert.Equal(2, weakEntrantId == handicapMatch.Player1Id
            ? handicapMatch.Player1Score
            : handicapMatch.Player2Score);
        for (var rack = 0; rack < 4; rack++) await RecordAsync(handicapMatch, strongEntrantId);
        for (var rack = 0; rack < 3; rack++) await RecordAsync(handicapMatch, weakEntrantId);
        Assert.Equal(MatchStatus.AwaitingConfirmation, handicapMatch.Status);
        Assert.Equal(4, handicapMatch.Player1Id == strongEntrantId ? handicapMatch.Player1Score : handicapMatch.Player2Score);
        Assert.Equal(5, handicapMatch.Player1Id == weakEntrantId ? handicapMatch.Player1Score : handicapMatch.Player2Score);
        await ConfirmAsync(handicapMatch);

        var specialRatings = await context.RatingTransactions
            .Where(transaction => transaction.MatchId == handicapMatch.Id)
            .OrderByDescending(transaction => transaction.RacksWon)
            .ToListAsync();
        Assert.Equal([4, 3], specialRatings.Select(transaction => transaction.RacksWon));

        foreach (var match in groupMatches.Where(match => match.Id != handicapMatch.Id))
        {
            await CompleteForPlayer1Async(match);
        }

        Assert.All(groups, group =>
        {
            var groupResults = standings.Calculate(
                groupStage,
                group.Members.Select(member => entrants.Single(entrant => entrant.Id == member.EntrantId)),
                groupMatches.Where(match => match.GroupId == group.Id));
            Assert.Equal(4, groupResults.Count);
            Assert.Equal([1, 2, 3, 4], groupResults.Select(result => result.Rank));
        });

        var bracket = await draw.GenerateGroupToBracketAsync(groupStage.Id, knockoutStage.Id, 2);
        Assert.Equal(7, bracket.Count);
        var safetyCounter = 0;
        while (bracket.Any(match => match.Status is not (MatchStatus.Confirmed or MatchStatus.Cancelled)))
        {
            var playable = bracket.FirstOrDefault(match =>
                match.Status == MatchStatus.Scheduled && match.Player1Id.HasValue && match.Player2Id.HasValue);
            Assert.NotNull(playable);
            await CompleteForPlayer1Async(playable);
            Assert.True(++safetyCounter <= 7, "Bracket progression did not converge.");
        }

        var final = bracket.Single(match => !match.NextMatchId.HasValue);
        Assert.Equal(MatchStatus.Confirmed, final.Status);
        Assert.NotNull(final.WinnerId);
        tournament.Status = TournamentStatus.Completed;
        await context.SaveChangesAsync();

        Assert.Equal(TournamentStatus.Completed, tournament.Status);
        Assert.Equal(31, await context.Matches.CountAsync());
        Assert.Equal(62, await context.RatingTransactions.CountAsync());
        Assert.True(await context.AuditLogs.CountAsync(log => log.Action == "MatchConfirmed") >= 31);

        async Task StartAsync(Match match)
        {
            var result = await matchControl.StartAsync(match.Id, match.Version);
            Assert.True(result.Success, result.ErrorMessage);
        }

        async Task RecordAsync(Match match, int winnerId)
        {
            var result = await matchControl.RecordRackAsync(match.Id, winnerId, match.Version, match.Player1Id);
            Assert.True(result.Success, result.ErrorMessage);
        }

        async Task ConfirmAsync(Match match)
        {
            var result = await matchControl.ConfirmAsync(match.Id, match.Version);
            Assert.True(result.Success, result.ErrorMessage);
        }

        async Task CompleteForPlayer1Async(Match match)
        {
            await StartAsync(match);
            var attempts = 0;
            while (match.Status == MatchStatus.InProgress)
            {
                await RecordAsync(match, match.Player1Id!.Value);
                Assert.True(++attempts <= 10, "Match did not reach its configured race.");
            }
            await ConfirmAsync(match);
        }
    }
}

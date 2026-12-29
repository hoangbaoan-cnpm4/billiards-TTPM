using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Billiards.Web.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Billiards.Tests.Services
{
    public class RatingServiceTests
    {
        private AppDbContext GetMemoryContext()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;
            return new AppDbContext(options);
        }

        private TournamentEntrant CreateEntrant(int entrantId, int tournamentId, Guid athleteId, Athlete athlete)
        {
            return new TournamentEntrant
            {
                Id = entrantId,
                TournamentId = tournamentId,
                Members = new List<TournamentEntrantMember>
                {
                    new TournamentEntrantMember
                    {
                        AthleteId = athleteId,
                        Athlete = athlete
                    }
                }
            };
        }

        [Fact]
        public async Task CalculateAndApplyRatingAsync_uses_actual_racks_and_excludes_handicap()
        {
            // Arrange
            using var context = GetMemoryContext();
            var service = new RatingService(context);

            var tournament = new Tournament { Id = 1, IsRated = true, Name = "Test", Slug = "test" };
            
            var athleteAId = Guid.NewGuid();
            var athleteBId = Guid.NewGuid();
            var athleteA = new Athlete { Id = athleteAId, GlobalRating = 1000, RatedMatchCount = 15, DisplayName = "A", InternalNameKey = "a", NormalizedName = "a", SearchName = "a" };
            var athleteB = new Athlete { Id = athleteBId, GlobalRating = 1000, RatedMatchCount = 15, DisplayName = "B", InternalNameKey = "b", NormalizedName = "b", SearchName = "b" };

            var entrantA = CreateEntrant(1, 1, athleteAId, athleteA);
            var entrantB = CreateEntrant(2, 1, athleteBId, athleteB);

            var match = new Match
            {
                Id = 1,
                TournamentId = 1,
                Tournament = tournament,
                Player1Id = 1,
                Player2Id = 2,
                Player1 = entrantA,
                Player2 = entrantB,
                Status = MatchStatus.Confirmed,
                Player1Score = 4,
                Player2Score = 5,
                Player1ActualRacks = 4,
                Player2ActualRacks = 3,
                Player1HandicapRacks = 0,
                Player2HandicapRacks = 2,
                WinnerId = entrantB.Id
            };

            context.Tournaments.Add(tournament);
            context.Athletes.AddRange(athleteA, athleteB);
            context.TournamentEntrants.AddRange(entrantA, entrantB);
            context.Matches.Add(match);
            await context.SaveChangesAsync();

            // Act
            await service.CalculateAndApplyRatingAsync(match.Id);

            // Assert
            var updatedAthleteA = await context.Athletes.FindAsync(athleteAId);
            var updatedAthleteB = await context.Athletes.FindAsync(athleteBId);

            Assert.NotNull(updatedAthleteA);
            Assert.NotNull(updatedAthleteB);
            Assert.True(updatedAthleteA.GlobalRating > 1000); // A won more actual racks despite losing 4-5 officially.
            Assert.True(updatedAthleteB.GlobalRating < 1000); // B's two handicap racks are excluded.
            Assert.Equal(16, updatedAthleteA.RatedMatchCount);
        }

        [Fact]
        public async Task CalculateAndApplyRatingAsync_ShouldNotUpdate_WhenTournamentIsNotRated()
        {
            // Arrange
            using var context = GetMemoryContext();
            var service = new RatingService(context);

            var tournament = new Tournament { Id = 1, IsRated = false, Name = "Test", Slug = "test" };
            
            var athleteAId = Guid.NewGuid();
            var athleteBId = Guid.NewGuid();
            var athleteA = new Athlete { Id = athleteAId, GlobalRating = 1000, DisplayName = "A", InternalNameKey = "a", NormalizedName = "a", SearchName = "a" };
            var athleteB = new Athlete { Id = athleteBId, GlobalRating = 1000, DisplayName = "B", InternalNameKey = "b", NormalizedName = "b", SearchName = "b" };
            
            var entrantA = CreateEntrant(1, 1, athleteAId, athleteA);
            var entrantB = CreateEntrant(2, 1, athleteBId, athleteB);

            var match = new Match
            {
                Id = 1,
                Tournament = tournament,
                Player1 = entrantA,
                Player2 = entrantB,
                Status = MatchStatus.Confirmed,
                Player1Score = 10,
                Player2Score = 5,
                Player1ActualRacks = 10,
                Player2ActualRacks = 5
            };

            context.Tournaments.Add(tournament);
            context.Athletes.AddRange(athleteA, athleteB);
            context.TournamentEntrants.AddRange(entrantA, entrantB);
            context.Matches.Add(match);
            await context.SaveChangesAsync();

            // Act
            await service.CalculateAndApplyRatingAsync(match.Id);

            // Assert
            var updatedAthleteA = await context.Athletes.FindAsync(athleteAId);
            Assert.NotNull(updatedAthleteA);
            Assert.Equal(1000, updatedAthleteA.GlobalRating); // Should remain unchanged
        }

        [Fact]
        public async Task CalculateAndApplyRatingAsync_never_rates_doubles()
        {
            using var context = GetMemoryContext();
            var service = new RatingService(context);
            var tournament = new Tournament
            {
                Id = 1,
                IsRated = true, // Crafted/legacy invalid value must still be rejected by the rating boundary.
                Format = TournamentFormat.Doubles,
                Name = "Doubles",
                Slug = "doubles"
            };
            var athleteA = new Athlete { Id = Guid.NewGuid(), GlobalRating = 1000, DisplayName = "A", InternalNameKey = "a", NormalizedName = "a", SearchName = "a" };
            var athleteB = new Athlete { Id = Guid.NewGuid(), GlobalRating = 1000, DisplayName = "B", InternalNameKey = "b", NormalizedName = "b", SearchName = "b" };
            var entrantA = CreateEntrant(1, 1, athleteA.Id, athleteA);
            var entrantB = CreateEntrant(2, 1, athleteB.Id, athleteB);
            var match = new Match
            {
                Id = 1,
                TournamentId = tournament.Id,
                Tournament = tournament,
                Player1Id = entrantA.Id,
                Player2Id = entrantB.Id,
                Player1 = entrantA,
                Player2 = entrantB,
                Status = MatchStatus.Confirmed,
                Player1ActualRacks = 5,
                Player2ActualRacks = 3
            };

            context.AddRange(tournament, athleteA, athleteB, entrantA, entrantB, match);
            await context.SaveChangesAsync();

            await service.CalculateAndApplyRatingAsync(match.Id);

            Assert.Equal(1000, athleteA.GlobalRating);
            Assert.Equal(1000, athleteB.GlobalRating);
            Assert.Empty(context.RatingTransactions);
        }

        [Fact]
        public async Task PrepareRevertLatestAsync_rejects_a_historical_match_when_a_later_rating_exists()
        {
            using var context = GetMemoryContext();
            var athleteA = new Athlete { Id = Guid.NewGuid(), GlobalRating = 1020, RatedMatchCount = 2, DisplayName = "A", InternalNameKey = "a", NormalizedName = "a", SearchName = "a" };
            var athleteB = new Athlete { Id = Guid.NewGuid(), GlobalRating = 990, RatedMatchCount = 1, DisplayName = "B", InternalNameKey = "b", NormalizedName = "b", SearchName = "b" };
            var firstTimestamp = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            context.AddRange(athleteA, athleteB);
            context.RatingTransactions.AddRange(
                new RatingTransaction
                {
                    Id = 1,
                    MatchId = 10,
                    AthleteId = athleteA.Id,
                    Athlete = athleteA,
                    RatingBefore = 1000,
                    RatingAfter = 1010,
                    Delta = 10,
                    CreatedAtUtc = firstTimestamp
                },
                new RatingTransaction
                {
                    Id = 2,
                    MatchId = 10,
                    AthleteId = athleteB.Id,
                    Athlete = athleteB,
                    RatingBefore = 1000,
                    RatingAfter = 990,
                    Delta = -10,
                    CreatedAtUtc = firstTimestamp
                },
                new RatingTransaction
                {
                    Id = 3,
                    MatchId = 11,
                    AthleteId = athleteA.Id,
                    Athlete = athleteA,
                    RatingBefore = 1010,
                    RatingAfter = 1020,
                    Delta = 10,
                    CreatedAtUtc = firstTimestamp.AddHours(1)
                });
            await context.SaveChangesAsync();
            var service = new RatingService(context);

            var result = await service.PrepareRevertLatestAsync(10);

            Assert.False(result.Success);
            Assert.Contains("đã có trận tính rating phát sinh sau", result.ErrorMessage);
            Assert.Equal(1020, athleteA.GlobalRating);
            Assert.Equal(3, await context.RatingTransactions.CountAsync());
        }

        [Fact]
        public async Task PrepareRevertLatestAsync_reverts_both_athletes_when_match_is_latest()
        {
            using var context = GetMemoryContext();
            var athleteA = new Athlete { Id = Guid.NewGuid(), GlobalRating = 1010, RatedMatchCount = 1, DisplayName = "A", InternalNameKey = "a", NormalizedName = "a", SearchName = "a" };
            var athleteB = new Athlete { Id = Guid.NewGuid(), GlobalRating = 990, RatedMatchCount = 1, DisplayName = "B", InternalNameKey = "b", NormalizedName = "b", SearchName = "b" };
            context.AddRange(athleteA, athleteB);
            context.RatingTransactions.AddRange(
                new RatingTransaction { Id = 1, MatchId = 10, AthleteId = athleteA.Id, Athlete = athleteA, RatingBefore = 1000, RatingAfter = 1010, Delta = 10 },
                new RatingTransaction { Id = 2, MatchId = 10, AthleteId = athleteB.Id, Athlete = athleteB, RatingBefore = 1000, RatingAfter = 990, Delta = -10 });
            await context.SaveChangesAsync();
            var service = new RatingService(context);

            var result = await service.PrepareRevertLatestAsync(10);
            await context.SaveChangesAsync();

            Assert.True(result.Success);
            Assert.True(result.HasTransactions);
            Assert.Equal(1000, athleteA.GlobalRating);
            Assert.Equal(1000, athleteB.GlobalRating);
            Assert.Equal(0, athleteA.RatedMatchCount);
            Assert.Empty(context.RatingTransactions);
        }

        [Fact]
        public async Task RebuildAllFromHistoryAsync_RecalculatesMergedHistoryAndKeepsItRevertible()
        {
            using var context = GetMemoryContext();
            var tournament = new Tournament { Id = 1, IsRated = true, Name = "Test", Slug = "test" };
            var source = Athlete("Source", 1020, 1);
            var target = Athlete("Target", 980, 1);
            var opponent1 = Athlete("Opponent 1", 980, 1);
            var opponent2 = Athlete("Opponent 2", 1020, 1);
            var sourceEntrant = CreateEntrant(1, 1, source.Id, source);
            var opponent1Entrant = CreateEntrant(2, 1, opponent1.Id, opponent1);
            var targetEntrant = CreateEntrant(3, 1, target.Id, target);
            var opponent2Entrant = CreateEntrant(4, 1, opponent2.Id, opponent2);
            var firstMatch = RatedMatch(1, sourceEntrant, opponent1Entrant, 5, 0);
            var secondMatch = RatedMatch(2, targetEntrant, opponent2Entrant, 0, 5);
            var firstTime = new DateTime(2026, 1, 1, 1, 0, 0, DateTimeKind.Utc);
            var secondTime = firstTime.AddHours(1);

            context.AddRange(tournament, source, target, opponent1, opponent2);
            context.AddRange(sourceEntrant, opponent1Entrant, targetEntrant, opponent2Entrant);
            context.AddRange(firstMatch, secondMatch);
            context.RatingTransactions.AddRange(
                Transaction(1, firstMatch.Id, source, 1000, 1020, firstTime),
                Transaction(2, firstMatch.Id, opponent1, 1000, 980, firstTime),
                Transaction(3, secondMatch.Id, target, 1000, 980, secondTime),
                Transaction(4, secondMatch.Id, opponent2, 1000, 1020, secondTime));
            await context.SaveChangesAsync();

            sourceEntrant.Members.Single().AthleteId = target.Id;
            sourceEntrant.Members.Single().Athlete = target;
            var sourceTransaction = await context.RatingTransactions.SingleAsync(item => item.Id == 1);
            sourceTransaction.AthleteId = target.Id;
            sourceTransaction.Athlete = target;
            await context.SaveChangesAsync();

            var service = new RatingService(context);
            await service.RebuildAllFromHistoryAsync();

            var targetHistory = await context.RatingTransactions
                .Where(item => item.AthleteId == target.Id)
                .OrderBy(item => item.CreatedAtUtc)
                .ToListAsync();
            Assert.Equal(2, targetHistory.Count);
            Assert.Equal(targetHistory[0].RatingAfter, targetHistory[1].RatingBefore);
            Assert.Equal(targetHistory[1].RatingAfter, target.GlobalRating);
            Assert.Equal(2, target.RatedMatchCount);
            Assert.Equal(firstTime, targetHistory[0].CreatedAtUtc);
            Assert.Equal(secondTime, targetHistory[1].CreatedAtUtc);

            var revert = await service.PrepareRevertLatestAsync(secondMatch.Id);
            Assert.True(revert.Success);

            Athlete Athlete(string name, int rating, int count) => new()
            {
                Id = Guid.NewGuid(),
                DisplayName = name,
                InternalNameKey = name,
                NormalizedName = name,
                SearchName = name,
                GlobalRating = rating,
                RatedMatchCount = count
            };

            Match RatedMatch(
                int id,
                TournamentEntrant player1,
                TournamentEntrant player2,
                int player1Racks,
                int player2Racks) => new()
            {
                Id = id,
                TournamentId = tournament.Id,
                Tournament = tournament,
                Player1Id = player1.Id,
                Player1 = player1,
                Player2Id = player2.Id,
                Player2 = player2,
                Status = MatchStatus.Confirmed,
                Player1ActualRacks = player1Racks,
                Player2ActualRacks = player2Racks
            };

            RatingTransaction Transaction(
                int id,
                int matchId,
                Athlete athlete,
                int before,
                int after,
                DateTime createdAt) => new()
            {
                Id = id,
                MatchId = matchId,
                AthleteId = athlete.Id,
                Athlete = athlete,
                RatingBefore = before,
                RatingAfter = after,
                Delta = after - before,
                CreatedAtUtc = createdAt
            };
        }
    }
}

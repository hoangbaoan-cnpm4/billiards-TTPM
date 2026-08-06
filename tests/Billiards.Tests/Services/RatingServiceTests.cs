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
        public async Task CalculateAndApplyRatingAsync_ShouldUpdateElo_WhenMatchIsConfirmed()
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
                Player1Score = 10,
                Player2Score = 5,
                HandicapA = 0,
                HandicapB = 0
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
            Assert.True(updatedAthleteA.GlobalRating > 1000); // Winner Elo should increase
            Assert.True(updatedAthleteB.GlobalRating < 1000); // Loser Elo should decrease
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
                Player2Score = 5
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
    }
}

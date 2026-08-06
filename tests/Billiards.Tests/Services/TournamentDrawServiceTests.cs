using System.Collections.Generic;
using System.Linq;
using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Billiards.Web.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Billiards.Tests.Services
{
    public class TournamentDrawServiceTests
    {
        private AppDbContext GetMemoryContext()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(databaseName: System.Guid.NewGuid().ToString())
                .Options;
            return new AppDbContext(options);
        }

        [Fact]
        public void GenerateKnockoutBracket_EvenParticipants_ShouldCreateCorrectNumberOfMatches()
        {
            // Arrange
            using var context = GetMemoryContext();
            var service = new TournamentDrawService(context);

            var stage = new TournamentStage { Type = StageType.SingleElimination };
            var participants = new List<TournamentEntrant>();
            for (int i = 1; i <= 8; i++)
            {
                participants.Add(new TournamentEntrant { Id = i });
            }

            // Act
            var matches = service.GenerateKnockoutBracket(stage, participants);

            // Assert
            // 8 participants -> 4 quarter-finals, 2 semi-finals, 1 final = 7 matches
            Assert.Equal(7, matches.Count);
            
            // Check round 1 matches
            var round1Matches = matches.Where(m => m.BracketNode != null && m.BracketNode.StartsWith("R1")).ToList();
            Assert.Equal(4, round1Matches.Count);
            Assert.All(round1Matches, m => Assert.NotNull(m.Player1Id));
            Assert.All(round1Matches, m => Assert.NotNull(m.Player2Id));
        }

        [Fact]
        public void GenerateKnockoutBracket_OddParticipants_ShouldHandleByes()
        {
            // Arrange
            using var context = GetMemoryContext();
            var service = new TournamentDrawService(context);

            var stage = new TournamentStage { Type = StageType.SingleElimination };
            var participants = new List<TournamentEntrant>();
            for (int i = 1; i <= 5; i++) // 5 participants -> needs 3 byes in a 8-slot bracket
            {
                participants.Add(new TournamentEntrant { Id = i });
            }

            // Act
            var matches = service.GenerateKnockoutBracket(stage, participants);

            // Assert
            // 8 slots -> 4 matches in R1, 2 in R2, 1 in R3 = 7 matches total
            Assert.Equal(7, matches.Count);

            var round1Matches = matches.Where(m => m.BracketNode != null && m.BracketNode.StartsWith("R1")).ToList();
            Assert.Equal(4, round1Matches.Count);
            
            // Some matches in Round 1 should have a missing Player2 (which is a Bye)
            var matchesWithBye = round1Matches.Where(m => m.Player1Id == null || m.Player2Id == null).ToList();
            Assert.Equal(3, matchesWithBye.Count); // 8 slots - 5 players = 3 byes
        }
    }
}

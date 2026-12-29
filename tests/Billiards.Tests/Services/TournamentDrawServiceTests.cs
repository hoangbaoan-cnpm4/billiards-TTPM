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
        public async Task GenerateKnockoutBracket_EvenParticipants_ShouldCreateCorrectNumberOfMatches()
        {
            // Arrange
            using var context = GetMemoryContext();
            var service = new TournamentDrawService(context, new MatchRulesSnapshotService(context), new StandingsService());

            var stage = new TournamentStage { Type = StageType.SingleElimination, Race = 5 };
            var participants = new List<TournamentEntrant>();
            for (int i = 1; i <= 8; i++)
            {
                participants.Add(new TournamentEntrant { Id = i });
            }

            // Act
            var matches = await service.GenerateKnockoutBracketAsync(stage, participants);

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
        public async Task GenerateKnockoutBracket_OddParticipants_ShouldHandleByes()
        {
            // Arrange
            using var context = GetMemoryContext();
            var service = new TournamentDrawService(context, new MatchRulesSnapshotService(context), new StandingsService());

            var stage = new TournamentStage { Type = StageType.SingleElimination, Race = 5 };
            var participants = new List<TournamentEntrant>();
            for (int i = 1; i <= 5; i++) // 5 participants -> needs 3 byes in a 8-slot bracket
            {
                participants.Add(new TournamentEntrant { Id = i });
            }

            // Act
            var matches = await service.GenerateKnockoutBracketAsync(stage, participants);

            // Assert
            // 8 slots -> 4 matches in R1, 2 in R2, 1 in R3 = 7 matches total
            Assert.Equal(7, matches.Count);

            var round1Matches = matches.Where(m => m.BracketNode != null && m.BracketNode.StartsWith("R1")).ToList();
            Assert.Equal(4, round1Matches.Count);
            
            // Some matches in Round 1 should have a missing Player2 (which is a Bye)
            var matchesWithBye = round1Matches.Where(m => m.Player1Id == null || m.Player2Id == null).ToList();
            Assert.Equal(3, matchesWithBye.Count); // 8 slots - 5 players = 3 byes
        }

        [Fact]
        public async Task GenerateKnockoutBracket_TwoPlayerDoubleElimination_ShouldCreatePlayableGraph()
        {
            using var context = GetMemoryContext();
            var service = new TournamentDrawService(context, new MatchRulesSnapshotService(context), new StandingsService());
            var stage = new TournamentStage { Type = StageType.DoubleElimination, Race = 5 };
            var participants = new List<TournamentEntrant>
            {
                new() { Id = 1 },
                new() { Id = 2 }
            };

            var matches = await service.GenerateKnockoutBracketAsync(stage, participants);

            Assert.Equal(3, matches.Count);
            Assert.Equal(new[] { "W-R1-M1", "GF-1", "GF-2" }, matches.Select(match => match.BracketNode));
            Assert.Same(matches[1], matches[0].NextMatch);
            Assert.Same(matches[1], matches[0].NextLoserMatch);
        }

        [Fact]
        public async Task GenerateSwissPairings_RequiresCurrentRoundToFinishAndRotatesBye()
        {
            using var context = GetMemoryContext();
            var tournament = new Tournament { Id = 1, Name = "Swiss", Slug = "swiss" };
            var stage = new TournamentStage
            {
                Id = 1,
                TournamentId = tournament.Id,
                Tournament = tournament,
                Name = "Swiss",
                Type = StageType.SwissSystem,
                Race = 5
            };
            var entrants = Enumerable.Range(1, 5)
                .Select(id => new TournamentEntrant { Id = id, TournamentId = tournament.Id, Tournament = tournament })
                .ToList();
            context.AddRange(tournament, stage);
            context.TournamentEntrants.AddRange(entrants);
            await context.SaveChangesAsync();
            var service = new TournamentDrawService(context, new MatchRulesSnapshotService(context), new StandingsService());

            var firstRound = await service.GenerateSwissPairingsAsync(stage.Id);
            var firstBye = firstRound.Single(match => match.Status == MatchStatus.Walkover).WinnerId;
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.GenerateSwissPairingsAsync(stage.Id));

            foreach (var match in firstRound.Where(match => match.Status == MatchStatus.Scheduled))
            {
                match.Status = MatchStatus.Confirmed;
                match.Player1Score = 5;
                match.Player2Score = 3;
                match.WinnerId = match.Player1Id;
            }
            await context.SaveChangesAsync();

            var secondRound = await service.GenerateSwissPairingsAsync(stage.Id);
            var secondBye = secondRound.Single(match => match.Status == MatchStatus.Walkover).WinnerId;
            Assert.NotEqual(firstBye, secondBye);
        }

        [Fact]
        public async Task GenerateRoundRobinMatches_IsIdempotent()
        {
            using var context = GetMemoryContext();
            var tournament = new Tournament { Id = 1, Name = "Round robin", Slug = "round-robin" };
            var stage = new TournamentStage
            {
                Id = 1,
                TournamentId = tournament.Id,
                Tournament = tournament,
                Name = "Groups",
                Type = StageType.RoundRobin,
                Race = 5
            };
            var entrants = Enumerable.Range(1, 4)
                .Select(id => new TournamentEntrant { Id = id, TournamentId = tournament.Id, Tournament = tournament })
                .ToList();
            var group = new TournamentGroup { Id = 1, StageId = stage.Id, Stage = stage, Name = "A" };
            foreach (var entrant in entrants)
            {
                group.Members.Add(new GroupMember { EntrantId = entrant.Id, Entrant = entrant });
            }
            context.AddRange(tournament, stage, group);
            context.TournamentEntrants.AddRange(entrants);
            await context.SaveChangesAsync();
            var service = new TournamentDrawService(context, new MatchRulesSnapshotService(context), new StandingsService());

            var first = await service.GenerateRoundRobinMatchesAsync(stage.Id);
            var second = await service.GenerateRoundRobinMatchesAsync(stage.Id);

            Assert.Equal(6, first.Count);
            Assert.Equal(6, second.Count);
            Assert.Equal(6, await context.Matches.CountAsync());
        }

        [Fact]
        public async Task GenerateGroupToBracket_ThreeGroupsFourQualifiers_AvoidsGroupStageRematch()
        {
            using var context = GetMemoryContext();
            var scenario = await SeedThreeGroupsAsync(context);
            var service = new TournamentDrawService(context, new MatchRulesSnapshotService(context), new StandingsService());

            var bracket = await service.GenerateGroupToBracketAsync(
                scenario.GroupStage.Id,
                scenario.KnockoutStage.Id,
                advancePerGroup: 2,
                advanceFormat: "3G-4");

            var openingMatches = bracket.Where(match => match.BracketNode != null && match.BracketNode.StartsWith("R1")).ToList();
            Assert.Equal(2, openingMatches.Count);
            Assert.All(openingMatches, match =>
                Assert.NotEqual(scenario.GroupByEntrant[match.Player1Id!.Value], scenario.GroupByEntrant[match.Player2Id!.Value]));

            // The best runner-up is 2A. It must not immediately replay 1A.
            Assert.DoesNotContain(openingMatches, match =>
                (match.Player1Id == 1 && match.Player2Id == 2) ||
                (match.Player1Id == 2 && match.Player2Id == 1));
        }

        [Fact]
        public async Task GenerateGroupToBracket_ThreeGroupsEightQualifiers_AvoidsAllGroupStageRematches()
        {
            using var context = GetMemoryContext();
            var scenario = await SeedThreeGroupsAsync(context);
            var service = new TournamentDrawService(context, new MatchRulesSnapshotService(context), new StandingsService());

            var bracket = await service.GenerateGroupToBracketAsync(
                scenario.GroupStage.Id,
                scenario.KnockoutStage.Id,
                advancePerGroup: 3,
                advanceFormat: "3G-8");

            var openingMatches = bracket.Where(match => match.BracketNode != null && match.BracketNode.StartsWith("R1")).ToList();
            Assert.Equal(4, openingMatches.Count);
            Assert.All(openingMatches, match =>
                Assert.NotEqual(scenario.GroupByEntrant[match.Player1Id!.Value], scenario.GroupByEntrant[match.Player2Id!.Value]));
        }

        [Fact]
        public async Task GenerateGroupToBracket_UsesConfiguredPointsIncludingDraws()
        {
            using var context = GetMemoryContext();
            var tournament = new Tournament { Id = 1, Name = "Groups", Slug = "groups" };
            var groupStage = new TournamentStage
            {
                Id = 1,
                TournamentId = tournament.Id,
                Tournament = tournament,
                Name = "Groups",
                Type = StageType.RoundRobin,
                Race = 5,
                PointsForWin = 3,
                PointsForDraw = 1
            };
            var knockoutStage = new TournamentStage
            {
                Id = 2,
                TournamentId = tournament.Id,
                Tournament = tournament,
                Name = "Knockout",
                Type = StageType.SingleElimination,
                Race = 5
            };
            var entrants = Enumerable.Range(1, 3)
                .Select(id => new TournamentEntrant { Id = id, TournamentId = tournament.Id, Tournament = tournament })
                .ToList();
            var group = new TournamentGroup { Id = 1, StageId = groupStage.Id, Stage = groupStage, Name = "A" };
            foreach (var entrant in entrants)
            {
                group.Members.Add(new GroupMember { EntrantId = entrant.Id, Entrant = entrant });
            }
            context.AddRange(tournament, groupStage, knockoutStage, group);
            context.TournamentEntrants.AddRange(entrants);
            context.Matches.AddRange(
                FinalGroupMatch(1, 2, 4, 4, null),
                FinalGroupMatch(1, 3, 3, 3, null),
                FinalGroupMatch(2, 3, 5, 2, 2));
            await context.SaveChangesAsync();
            var service = new TournamentDrawService(context, new MatchRulesSnapshotService(context), new StandingsService());

            var bracket = await service.GenerateGroupToBracketAsync(groupStage.Id, knockoutStage.Id, 2);

            Assert.Single(bracket);
            Assert.Equal(2, bracket[0].Player1Id);
            Assert.Equal(1, bracket[0].Player2Id);

            Match FinalGroupMatch(int player1Id, int player2Id, int player1Score, int player2Score, int? winnerId) => new()
            {
                TournamentId = tournament.Id,
                Tournament = tournament,
                StageId = groupStage.Id,
                Stage = groupStage,
                GroupId = group.Id,
                Group = group,
                Player1Id = player1Id,
                Player2Id = player2Id,
                Player1Score = player1Score,
                Player2Score = player2Score,
                WinnerId = winnerId,
                Status = MatchStatus.Confirmed
            };
        }

        private static async System.Threading.Tasks.Task<(TournamentStage GroupStage, TournamentStage KnockoutStage, Dictionary<int, int> GroupByEntrant)> SeedThreeGroupsAsync(AppDbContext context)
        {
            var tournament = new Tournament { Id = 1, Name = "Three groups", Slug = "three-groups" };
            var groupStage = new TournamentStage
            {
                Id = 1,
                TournamentId = tournament.Id,
                Tournament = tournament,
                Name = "Groups",
                Type = StageType.RoundRobin,
                Race = 5
            };
            var knockoutStage = new TournamentStage
            {
                Id = 2,
                TournamentId = tournament.Id,
                Tournament = tournament,
                Name = "Knockout",
                Type = StageType.SingleElimination,
                Race = 5
            };
            var entrants = Enumerable.Range(1, 9)
                .Select(id => new TournamentEntrant { Id = id, TournamentId = tournament.Id, Tournament = tournament })
                .ToList();
            var groups = Enumerable.Range(0, 3)
                .Select(index => new TournamentGroup
                {
                    Id = index + 1,
                    StageId = groupStage.Id,
                    Stage = groupStage,
                    Name = ((char)('A' + index)).ToString()
                })
                .ToList();

            var groupByEntrant = new Dictionary<int, int>();
            for (var groupIndex = 0; groupIndex < groups.Count; groupIndex++)
            {
                foreach (var entrant in entrants.Skip(groupIndex * 3).Take(3))
                {
                    groups[groupIndex].Members.Add(new GroupMember { EntrantId = entrant.Id, Entrant = entrant });
                    groupByEntrant[entrant.Id] = groups[groupIndex].Id;
                }
            }

            context.AddRange(tournament, groupStage, knockoutStage);
            context.TournamentEntrants.AddRange(entrants);
            context.TournamentGroups.AddRange(groups);

            foreach (var group in groups)
            {
                var player1 = group.Members.ElementAt(0).EntrantId;
                var player2 = group.Members.ElementAt(1).EntrantId;
                var player3 = group.Members.ElementAt(2).EntrantId;
                context.Matches.AddRange(
                    FinalGroupMatch(group.Id, player1, player2),
                    FinalGroupMatch(group.Id, player1, player3),
                    FinalGroupMatch(group.Id, player2, player3));
            }

            await context.SaveChangesAsync();
            return (groupStage, knockoutStage, groupByEntrant);

            Match FinalGroupMatch(int groupId, int winnerId, int loserId) => new()
            {
                TournamentId = tournament.Id,
                Tournament = tournament,
                StageId = groupStage.Id,
                Stage = groupStage,
                GroupId = groupId,
                Player1Id = winnerId,
                Player2Id = loserId,
                Player1Score = 5,
                Player2Score = 0,
                WinnerId = winnerId,
                Status = MatchStatus.Confirmed
            };
        }
    }
}

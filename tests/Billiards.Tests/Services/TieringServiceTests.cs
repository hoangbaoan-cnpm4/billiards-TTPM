using System;
using System.Collections.Generic;
using System.Linq;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Services;
using Xunit;

namespace Billiards.Tests.Services
{
    public class TieringServiceTests
    {
        private readonly ITieringService _service;

        public TieringServiceTests()
        {
            _service = new TieringService();
        }

        private TournamentEntrant CreateEntrant(int id, int rating, Guid athleteId)
        {
            return new TournamentEntrant
            {
                Id = id,
                RatingSnapshot = rating,
                Members = new List<TournamentEntrantMember>
                {
                    new TournamentEntrantMember { AthleteId = athleteId }
                }
            };
        }

        [Fact]
        public void DivideByQuantity_EvenDistribution_ShouldDivideCorrectly()
        {
            // Arrange
            var entrants = new List<TournamentEntrant>
            {
                CreateEntrant(1, 600, Guid.NewGuid()),
                CreateEntrant(2, 550, Guid.NewGuid()),
                CreateEntrant(3, 400, Guid.NewGuid()),
                CreateEntrant(4, 350, Guid.NewGuid())
            };

            // Act
            _service.DivideByQuantity(entrants, 2);

            // Assert
            Assert.Equal(1, entrants.First(e => e.Id == 1).ProposedTier);
            Assert.Equal(1, entrants.First(e => e.Id == 2).ProposedTier);
            Assert.Equal(2, entrants.First(e => e.Id == 3).ProposedTier);
            Assert.Equal(2, entrants.First(e => e.Id == 4).ProposedTier);
        }

        [Fact]
        public void DivideByQuantity_OddDistribution_ShouldHandleRemainder()
        {
            // Arrange
            var entrants = new List<TournamentEntrant>
            {
                CreateEntrant(1, 600, Guid.NewGuid()),
                CreateEntrant(2, 550, Guid.NewGuid()),
                CreateEntrant(3, 400, Guid.NewGuid()),
                CreateEntrant(4, 350, Guid.NewGuid()),
                CreateEntrant(5, 300, Guid.NewGuid())
            };

            // Act
            _service.DivideByQuantity(entrants, 2);

            // Assert
            Assert.Equal(1, entrants.First(e => e.Id == 1).ProposedTier);
            Assert.Equal(1, entrants.First(e => e.Id == 2).ProposedTier);
            Assert.Equal(2, entrants.First(e => e.Id == 3).ProposedTier);
            Assert.Equal(2, entrants.First(e => e.Id == 4).ProposedTier);
            Assert.Equal(2, entrants.First(e => e.Id == 5).ProposedTier);
        }

        [Fact]
        public void DivideByThresholds_ShouldAssignTiersCorrectly()
        {
            // Arrange
            var entrants = new List<TournamentEntrant>
            {
                CreateEntrant(1, 600, Guid.NewGuid()),
                CreateEntrant(2, 450, Guid.NewGuid()),
                CreateEntrant(3, 200, Guid.NewGuid())
            };

            var thresholds = new List<TierThreshold>
            {
                new TierThreshold { Tier = 1, MinimumRating = 500 },
                new TierThreshold { Tier = 2, MinimumRating = 400 },
                new TierThreshold { Tier = 3, MinimumRating = 0 }
            };

            // Act
            _service.DivideByThresholds(entrants, thresholds);

            // Assert
            Assert.Equal(1, entrants.First(e => e.Id == 1).ProposedTier);
            Assert.Equal(2, entrants.First(e => e.Id == 2).ProposedTier);
            Assert.Equal(3, entrants.First(e => e.Id == 3).ProposedTier);
        }
    }
}

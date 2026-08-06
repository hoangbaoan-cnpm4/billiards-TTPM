using System.Collections.Generic;
using Billiards.Web.Domain.Entities;

namespace Billiards.Web.Services
{
    public interface ITieringService
    {
        /// <summary>
        /// Chia tier theo số lượng. Entrants phải có RatingSnapshot và RatedMatchCountSnapshot.
        /// </summary>
        void DivideByQuantity(List<TournamentEntrant> entrants, int numberOfTiers);

        /// <summary>
        /// Chia tier theo ngưỡng cố định. Entrants phải có RatingSnapshot.
        /// </summary>
        void DivideByThresholds(List<TournamentEntrant> entrants, List<TierThreshold> thresholds);
    }
}

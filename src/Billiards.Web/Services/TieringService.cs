using System;
using System.Collections.Generic;
using System.Linq;
using Billiards.Web.Domain.Entities;

namespace Billiards.Web.Services
{
    public class TieringService : ITieringService
    {
        public void DivideByQuantity(List<TournamentEntrant> entrants, int numberOfTiers)
        {
            if (entrants == null || !entrants.Any() || numberOfTiers <= 0) return;

            var sortedEntrants = entrants
                .OrderByDescending(e => e.RatingSnapshot ?? 0)
                .ThenByDescending(e => e.RatedMatchCountSnapshot ?? 0)
                .ThenBy(e => e.AthleteId)
                .ToList();

            int total = sortedEntrants.Count;

            if (numberOfTiers == 1 || total <= 1)
            {
                foreach (var e in sortedEntrants)
                {
                    e.ProposedTier = 1;
                    if (e.FinalTier == null) e.FinalTier = 1;
                }
                return;
            }

            var gaps = new List<(int Index, int Size)>();
            for (int i = 0; i < total - 1; i++)
            {
                int r1 = sortedEntrants[i].RatingSnapshot ?? 0;
                int r2 = sortedEntrants[i + 1].RatingSnapshot ?? 0;
                gaps.Add((i, r1 - r2));
            }

            int maxGap = gaps.Count > 0 ? gaps.Max(g => g.Size) : 0;

            if (maxGap == 0)
            {
                // Fallback to even division if all players have exactly the same rating
                int baseSize = total / numberOfTiers;
                int remainder = total % numberOfTiers;
                int currentIndex = 0;

                for (int tier = 1; tier <= numberOfTiers; tier++)
                {
                    int countForThisTier = baseSize + (tier <= remainder ? 1 : 0);
                    for (int i = 0; i < countForThisTier; i++)
                    {
                        if (currentIndex < total)
                        {
                            sortedEntrants[currentIndex].ProposedTier = tier;
                            if (sortedEntrants[currentIndex].FinalTier == null)
                            {
                                sortedEntrants[currentIndex].FinalTier = tier;
                            }
                            currentIndex++;
                        }
                    }
                }
                return;
            }

            // Clustering by finding the largest gaps
            var largestGaps = gaps
                .OrderByDescending(g => g.Size)
                .ThenBy(g => g.Index)
                .Take(numberOfTiers - 1)
                .Select(g => g.Index)
                .OrderBy(idx => idx)
                .ToList();

            int currentTier = 1;
            int gapPointer = 0;

            for (int i = 0; i < total; i++)
            {
                sortedEntrants[i].ProposedTier = currentTier;
                if (sortedEntrants[i].FinalTier == null)
                {
                    sortedEntrants[i].FinalTier = currentTier;
                }

                if (gapPointer < largestGaps.Count && i == largestGaps[gapPointer])
                {
                    currentTier++;
                    gapPointer++;
                }
            }
        }

        public void DivideByThresholds(List<TournamentEntrant> entrants, List<TierThreshold> thresholds)
        {
            if (entrants == null || !entrants.Any() || thresholds == null || !thresholds.Any()) return;

            // Sắp xếp thresholds theo tier tăng dần (1, 2, 3...) -> Minimum rating giảm dần
            var orderedThresholds = thresholds.OrderBy(t => t.Tier).ToList();

            foreach (var entrant in entrants)
            {
                int rating = entrant.RatingSnapshot ?? 0;
                int? proposedTier = null;

                foreach (var threshold in orderedThresholds)
                {
                    if (rating >= threshold.MinimumRating)
                    {
                        proposedTier = threshold.Tier;
                        break;
                    }
                }

                // Nếu không đạt ngưỡng nào (thấp hơn cả tier cuối cùng)
                // Thì xếp vào tier cuối cùng
                if (proposedTier == null)
                {
                    proposedTier = orderedThresholds.Last().Tier;
                }

                entrant.ProposedTier = proposedTier;
                if (entrant.FinalTier == null)
                {
                    entrant.FinalTier = proposedTier;
                }
            }
        }
    }
}

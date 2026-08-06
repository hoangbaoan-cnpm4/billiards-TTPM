using System;

namespace Billiards.Web.Domain.Entities
{
    public class TierThreshold
    {
        public int Id { get; set; }
        
        public int TournamentId { get; set; }
        public Tournament Tournament { get; set; } = null!;
        
        public int Tier { get; set; }
        public int MinimumRating { get; set; }
    }
}

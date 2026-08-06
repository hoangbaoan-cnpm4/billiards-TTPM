using System;

namespace Billiards.Web.Domain.Entities
{
    public class TierHandicapRule
    {
        public int Id { get; set; }
        
        public int TournamentId { get; set; }
        public Tournament Tournament { get; set; } = null!;
        
        public int? StageId { get; set; }
        public TournamentStage? Stage { get; set; }
        
        public int StrongerTier { get; set; }
        public int WeakerTier { get; set; }
        
        public int HandicapRacks { get; set; }
    }
}

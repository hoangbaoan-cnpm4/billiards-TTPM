using System;

namespace Billiards.Web.Domain.Entities
{
    public class RatingTransaction
    {
        public int Id { get; set; }

        public Guid AthleteId { get; set; }
        public Athlete Athlete { get; set; } = null!;

        public int MatchId { get; set; }
        public Match Match { get; set; } = null!;

        public int RatingBefore { get; set; }
        public int Delta { get; set; }
        public int RatingAfter { get; set; }

        public int RacksWon { get; set; } // WA or WB
        public int OpponentRacksWon { get; set; } // Opponent's real racks won
        public int KFactor { get; set; }

        public string FormulaVersion { get; set; } = "ELO_RACK_V1";
        
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    }
}

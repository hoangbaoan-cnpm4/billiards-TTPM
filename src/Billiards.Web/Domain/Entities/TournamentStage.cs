using System;
using Billiards.Web.Domain.Enums;

namespace Billiards.Web.Domain.Entities
{
    public class TournamentStage
    {
        public int Id { get; set; }
        
        public int TournamentId { get; set; }
        public Tournament Tournament { get; set; } = null!;
        
        public string Name { get; set; } = null!;
        public int Sequence { get; set; }
        public StageType Type { get; set; }
        public int Race { get; set; }
        
        // Properties for Group phase
        public int? GroupCount { get; set; }
        public int? ParticipantsToAdvancePerGroup { get; set; }
        
        // Single Elimination properties
        public bool HasThirdPlaceMatch { get; set; }
        
        public int? ExpectedMatchDurationMinutes { get; set; }
        public bool UseTournamentHandicapMatrix { get; set; } = true;
        
        public BreakRule BreakRule { get; set; } = BreakRule.WinnerBreaks;
        public bool WinByTwo { get; set; }
        public int? MaxRace { get; set; }
        public int CycleCount { get; set; } = 1;

        // Custom Pointing Rules
        public int PointsForWin { get; set; } = 3;
        public int PointsForDraw { get; set; } = 1;
        public int PointsForLoss { get; set; } = 0;
        public int PointsForWalkover { get; set; } = 3;

        // Tie-breaker rules
        public TieBreakerRule TieBreakerRule { get; set; } = TieBreakerRule.GameDifference;
    }
}

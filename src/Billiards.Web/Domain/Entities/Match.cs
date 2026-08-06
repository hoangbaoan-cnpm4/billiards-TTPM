using System;
using System.ComponentModel.DataAnnotations.Schema;
using Billiards.Web.Domain.Enums;

namespace Billiards.Web.Domain.Entities
{
    public class Match
    {
        public int Id { get; set; }
        
        public int TournamentId { get; set; }
        public Tournament Tournament { get; set; } = null!;
        
        public int StageId { get; set; }
        public TournamentStage Stage { get; set; } = null!;
        
        public int? GroupId { get; set; }
        public TournamentGroup? Group { get; set; }
        
        public string? BracketNode { get; set; } // e.g. R1-M1
        
        public int? Player1Id { get; set; }
        public TournamentEntrant? Player1 { get; set; }
        
        public int? Player2Id { get; set; }
        public TournamentEntrant? Player2 { get; set; }
        
        public int Player1Score { get; set; }
        public int Player2Score { get; set; }
        
        public int Player1BreakAndRun { get; set; }
        public int Player2BreakAndRun { get; set; }
        
        public int Player1HighRun { get; set; }
        public int Player2HighRun { get; set; }
        
        public int Player1Timeouts { get; set; }
        public int Player2Timeouts { get; set; }
        
        public int? TableId { get; set; }
        public string? TableName { get; set; }
        
        public int? HandicapA { get; set; }
        public int? HandicapB { get; set; }
        
        public int? Player1Handicap { get; set; }
        public int? Player2Handicap { get; set; }
        
        public MatchStatus Status { get; set; } = MatchStatus.Scheduled;
        
        public DateTime? ScheduledTimeUtc { get; set; }
        public DateTime? StartedAtUtc { get; set; }
        public DateTime? CompletedAtUtc { get; set; }
        
        public int? WinnerId { get; set; }
        public TournamentEntrant? Winner { get; set; }
        
        // For knockout progression
        public int? NextMatchId { get; set; }
        [ForeignKey("NextMatchId")]
        public Match? NextMatch { get; set; }
        public bool IsNextMatchPlayer1 { get; set; } // Nếu true, người thắng sẽ vào vị trí Player1 của NextMatch
        
        public int? NextLoserMatchId { get; set; }
        [ForeignKey("NextLoserMatchId")]
        public Match? NextLoserMatch { get; set; }
        public bool IsNextLoserMatchPlayer1 { get; set; } // Nếu true, người thua sẽ vào vị trí Player1 của NextLoserMatch
        
        [System.ComponentModel.DataAnnotations.ConcurrencyCheck]
        public int Version { get; set; } = 1;
    }
}

using System;

namespace Billiards.Web.Domain.Entities
{
    public class GroupMember
    {
        public int Id { get; set; }
        
        public int GroupId { get; set; }
        public TournamentGroup Group { get; set; } = null!;
        
        public int EntrantId { get; set; }
        public TournamentEntrant Entrant { get; set; } = null!;
        
        public int Points { get; set; }
        public int GamesWon { get; set; }
        public int GamesLost { get; set; }
        
        public int? Rank { get; set; } // Thứ hạng trong bảng
    }
}

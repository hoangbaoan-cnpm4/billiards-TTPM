using System;
using System.Collections.Generic;

namespace Billiards.Web.Domain.Entities
{
    public class TournamentGroup
    {
        public int Id { get; set; }
        
        public int StageId { get; set; }
        public TournamentStage Stage { get; set; } = null!;
        
        public string Name { get; set; } = null!; // Ví dụ: Bảng A, Bảng B
        
        public ICollection<GroupMember> Members { get; set; } = new List<GroupMember>();
    }
}

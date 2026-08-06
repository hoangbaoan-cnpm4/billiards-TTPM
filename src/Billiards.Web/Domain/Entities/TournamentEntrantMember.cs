using System;

namespace Billiards.Web.Domain.Entities
{
    public class TournamentEntrantMember
    {
        public int Id { get; set; }
        
        public int TournamentEntrantId { get; set; }
        public TournamentEntrant TournamentEntrant { get; set; } = null!;
        
        public Guid AthleteId { get; set; }
        public Athlete Athlete { get; set; } = null!;
    }
}

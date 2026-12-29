using System;
using Billiards.Web.Domain.Enums;

namespace Billiards.Web.Domain.Entities
{
    public class RegistrationRequest
    {
        public long Id { get; set; }
        
        public int TournamentId { get; set; }
        public Tournament Tournament { get; set; } = null!;
        
        public string PlayerName { get; set; } = null!;
        
        public Guid? ExistingAthleteId { get; set; }
        public Athlete? ExistingAthlete { get; set; }

        // ExistingAthleteId is only the athlete selected by the public form.
        // AthleteId and EntrantId are the authoritative links established by approval.
        public Guid? AthleteId { get; set; }
        public Athlete? Athlete { get; set; }

        public int? EntrantId { get; set; }
        public TournamentEntrant? Entrant { get; set; }

        public RegistrationRequestStatus Status { get; set; } = RegistrationRequestStatus.Pending;
        
        public string? ReviewedByUserId { get; set; }
        public DateTime? ReviewedAtUtc { get; set; }
        
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    }
}

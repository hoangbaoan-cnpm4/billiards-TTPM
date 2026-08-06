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

        public RegistrationRequestStatus Status { get; set; } = RegistrationRequestStatus.Pending;
        
        public string? ReviewedByUserId { get; set; }
        public DateTime? ReviewedAtUtc { get; set; }
        
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    }
}

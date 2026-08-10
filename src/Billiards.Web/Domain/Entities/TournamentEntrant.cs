using System;
using System.Collections.Generic;
using System.Linq;
using System.ComponentModel.DataAnnotations.Schema;

namespace Billiards.Web.Domain.Entities
{
    public class TournamentEntrant
    {
        public int Id { get; set; }
        
        public int TournamentId { get; set; }
        public Tournament Tournament { get; set; } = null!;
        
        public string? TeamName { get; set; }
        
        public bool IsCheckedIn { get; set; }
        public string? PaymentStatus { get; set; }
        
        public ICollection<TournamentEntrantMember> Members { get; set; } = new List<TournamentEntrantMember>();
        
        [NotMapped]
        public Athlete? Athlete => Members?.FirstOrDefault()?.Athlete;
        
        [NotMapped]
        public Guid? AthleteId => Members?.FirstOrDefault()?.AthleteId;

        [NotMapped]
        public string DisplayName => !string.IsNullOrWhiteSpace(TeamName)
            ? TeamName
            : string.Join(" / ", Members
                .Where(member => member.Athlete is not null)
                .Select(member => member.Athlete.DisplayName));
        
        public int? RatingSnapshot { get; set; }
        public int? RatedMatchCountSnapshot { get; set; }
        
        public int? ProposedTier { get; set; }
        public int? FinalTier { get; set; }
        public string? TierOverrideReason { get; set; }
        
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    }
}

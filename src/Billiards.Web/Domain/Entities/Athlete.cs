using System;
using System.Collections.Generic;

namespace Billiards.Web.Domain.Entities
{
    public class Athlete
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string DisplayName { get; set; } = null!;
        public string NormalizedName { get; set; } = null!;
        public string SearchName { get; set; } = null!;
        public string InternalNameKey { get; set; } = null!;
        
        public int GlobalRating { get; set; } = 1000;
        public int RatedMatchCount { get; set; } = 0;
        
        public bool IsNewbie => RatedMatchCount < 10;
        
        public bool IsActive { get; set; } = true;
        public bool IsMerged { get; set; } = false;
        public Guid? MergedTargetId { get; set; }
        
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

        public ICollection<AthleteAlias> Aliases { get; set; } = new List<AthleteAlias>();
    }
}

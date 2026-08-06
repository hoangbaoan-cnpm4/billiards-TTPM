using System;

namespace Billiards.Web.Domain.Entities
{
    public class AthleteAlias
    {
        public long Id { get; set; }
        public Guid AthleteId { get; set; }
        public Athlete Athlete { get; set; } = null!;
        
        public string AliasName { get; set; } = null!;
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    }
}

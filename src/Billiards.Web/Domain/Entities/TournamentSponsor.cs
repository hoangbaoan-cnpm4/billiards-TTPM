using System;
using Billiards.Web.Domain.Enums;

namespace Billiards.Web.Domain.Entities
{
    public class TournamentSponsor
    {
        public int Id { get; set; }
        
        public int TournamentId { get; set; }
        public Tournament Tournament { get; set; } = null!;
        
        public string Name { get; set; } = null!;
        public string? LogoUrl { get; set; }
        public string? WebsiteUrl { get; set; }
        
        public SponsorTier Tier { get; set; }
    }
}

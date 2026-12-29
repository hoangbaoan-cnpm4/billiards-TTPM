using System;
using System.Collections.Generic;
using Billiards.Web.Domain.Enums;

namespace Billiards.Web.Domain.Entities
{
    public class Tournament
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public string Slug { get; set; } = null!;
        public PoolGameType GameType { get; set; }
        public string? ShortDescription { get; set; }
        public string? RulesContent { get; set; }
        
        public DateTime RegistrationOpenAtUtc { get; set; }
        public DateTime RegistrationCloseAtUtc { get; set; }
        public DateTime? ExpectedStartDate { get; set; }
        public DateTime? ExpectedEndDate { get; set; }
        
        public int? MaxParticipants { get; set; }
        public bool IsRated { get; set; } = true;
        public int NumberOfTiers { get; set; } = 4;
        
        public TournamentStatus Status { get; set; } = TournamentStatus.Draft;
        
        public TournamentFormat Format { get; set; } = TournamentFormat.Singles;
        public ICollection<TournamentPrize> Prizes { get; set; } = new List<TournamentPrize>();
        public ICollection<TournamentSponsor> Sponsors { get; set; } = new List<TournamentSponsor>();

        public DateTime? DeletedAtUtc { get; set; }
        public string? DeletedByUserId { get; set; }
        public TournamentStatus? StatusBeforeArchive { get; set; }
    }
}

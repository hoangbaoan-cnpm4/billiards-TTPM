using System;

namespace Billiards.Web.Domain.Entities
{
    public class TournamentPrize
    {
        public int Id { get; set; }
        
        public int TournamentId { get; set; }
        public Tournament Tournament { get; set; } = null!;
        
        public string Title { get; set; } = null!;
        public decimal Amount { get; set; }
        public string Currency { get; set; } = "VND";
        public string? Description { get; set; }
        
        public bool IsSidePrize { get; set; }
    }
}

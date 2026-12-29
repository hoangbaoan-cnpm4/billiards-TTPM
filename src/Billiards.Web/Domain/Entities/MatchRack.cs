namespace Billiards.Web.Domain.Entities;

public sealed class MatchRack
{
    public long Id { get; set; }

    public int MatchId { get; set; }
    public Match Match { get; set; } = null!;

    public int Sequence { get; set; }

    public int WinnerEntrantId { get; set; }
    public TournamentEntrant WinnerEntrant { get; set; } = null!;

    public int? BreakerEntrantId { get; set; }
    public TournamentEntrant? BreakerEntrant { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string? CreatedByUserId { get; set; }

    public bool IsVoided { get; set; }
    public DateTime? VoidedAtUtc { get; set; }
    public string? VoidedByUserId { get; set; }
    public string? VoidReason { get; set; }
}

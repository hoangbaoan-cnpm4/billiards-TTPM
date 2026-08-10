using Billiards.Web.Domain.Entities;

namespace Billiards.Web.Services;

public interface IMatchControlService
{
    Task<MatchControlResult> StartAsync(int matchId, int version);
    Task<MatchControlResult> RecordRackAsync(int matchId, int winnerEntrantId, int version, int? firstBreakerEntrantId = null);
    Task<MatchControlResult> UndoLastRackAsync(int matchId, string reason, int version);
    Task<MatchControlResult> UpdateStatsAsync(int matchId, int player1BreakAndRunDelta, int player2BreakAndRunDelta, int player1TimeoutDelta, int player2TimeoutDelta, int version);
    Task<MatchControlResult> UpdateTableNameAsync(int matchId, string? tableName, int version);
    Task<MatchControlResult> EndAsync(int matchId, int version);
    Task<MatchControlResult> WalkoverAsync(int matchId, int winnerEntrantId, int version);
    Task<MatchControlResult> ConfirmAsync(int matchId, int version);
    Task<MatchControlResult> ReopenAsync(int matchId, string reason, int version);
}

public sealed record MatchControlResult(
    bool Success,
    string? ErrorMessage = null,
    Match? Match = null,
    bool MatchEnded = false,
    bool RequiresReload = false,
    bool IsConcurrencyConflict = false);

using System.Threading.Tasks;

namespace Billiards.Web.Services
{
    public interface IRatingService
    {
        Task CalculateAndApplyRatingAsync(int matchId);
        Task<RatingRevertResult> PrepareRevertLatestAsync(int matchId);
        Task RebuildAllFromHistoryAsync(CancellationToken cancellationToken = default);
    }

    public sealed record RatingRevertResult(bool Success, string? ErrorMessage = null, bool HasTransactions = false);
}

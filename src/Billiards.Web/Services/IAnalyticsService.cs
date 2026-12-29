namespace Billiards.Web.Services;

public interface IAnalyticsService
{
    Task<DashboardAnalytics> GetDashboardDataAsync(CancellationToken ct = default);
}

public sealed record DashboardAnalytics(
    IReadOnlyList<MonthlyCount> TournamentsByMonth,
    IReadOnlyList<TopAthleteEntry> TopAthletesByRating,
    WinRateDistribution WinRateDistribution,
    IReadOnlyList<RecentActivityEntry> RecentActivity);

public sealed record MonthlyCount(string Month, int Count);
public sealed record TopAthleteEntry(Guid AthleteId, string Name, int Rating, int Rank);
/// <summary>Phân bố tỷ lệ thắng chỉ từ các trận có RatingTransaction (trận tính rating).</summary>
public sealed record WinRateDistribution(int Under30, int Under50, int Under70, int Above70);
public sealed record RecentActivityEntry(string Action, string EntityType, string? UserName, DateTime OccurredAt);

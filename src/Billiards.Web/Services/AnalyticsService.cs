using Billiards.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace Billiards.Web.Services;

public sealed class AnalyticsService : IAnalyticsService
{
    private readonly AppDbContext _context;

    public AnalyticsService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<DashboardAnalytics> GetDashboardDataAsync(CancellationToken ct = default)
    {
        var currentMonth = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1);
        var firstMonth = currentMonth.AddMonths(-11);
        var tournamentDates = await _context.Tournaments
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(tournament => tournament.ExpectedStartDate >= firstMonth &&
                                 tournament.ExpectedStartDate < currentMonth.AddMonths(1))
            .Select(tournament => tournament.ExpectedStartDate)
            .ToListAsync(ct);
        var tournamentCounts = tournamentDates
            .Where(date => date.HasValue)
            .GroupBy(date => date!.Value.ToString("yyyy-MM"))
            .ToDictionary(group => group.Key, group => group.Count());
        var tournamentsByMonth = Enumerable.Range(0, 12)
            .Select(offset => firstMonth.AddMonths(offset).ToString("yyyy-MM"))
            .Select(month => new MonthlyCount(month, tournamentCounts.GetValueOrDefault(month)))
            .ToList();

        var topAthletesData = await _context.Athletes
            .AsNoTracking()
            .Where(athlete => !athlete.IsMerged && athlete.IsActive)
            .OrderByDescending(athlete => athlete.GlobalRating)
            .ThenBy(athlete => athlete.DisplayName)
            .Take(10)
            .Select(athlete => new { athlete.Id, athlete.DisplayName, athlete.GlobalRating })
            .ToListAsync(ct);
        var topAthletes = topAthletesData
            .Select((athlete, index) => new TopAthleteEntry(
                athlete.Id,
                athlete.DisplayName,
                athlete.GlobalRating,
                index + 1))
            .ToList();

        // RatingTransaction chỉ được tạo cho trận tính rating. Vì vậy biểu đồ này chủ ý
        // phản ánh win rate của rated matches, không phải toàn bộ confirmed/walkover matches.
        var athleteOutcomes = await _context.RatingTransactions
            .AsNoTracking()
            .GroupBy(transaction => transaction.AthleteId)
            .Select(group => new
            {
                Total = group.Count(),
                Wins = group.Count(transaction => transaction.RacksWon > transaction.OpponentRacksWon)
            })
            .ToListAsync(ct);
        var rates = athleteOutcomes
            .Where(outcome => outcome.Total > 0)
            .Select(outcome => (double)outcome.Wins / outcome.Total * 100)
            .ToList();
        var distribution = new WinRateDistribution(
            rates.Count(rate => rate < 30),
            rates.Count(rate => rate >= 30 && rate < 50),
            rates.Count(rate => rate >= 50 && rate < 70),
            rates.Count(rate => rate >= 70));

        var recentActivity = await _context.AuditLogs
            .AsNoTracking()
            .OrderByDescending(log => log.CreatedAtUtc)
            .Take(10)
            .Select(log => new RecentActivityEntry(
                log.Action,
                log.EntityType,
                log.UserName,
                log.CreatedAtUtc))
            .ToListAsync(ct);

        return new DashboardAnalytics(tournamentsByMonth, topAthletes, distribution, recentActivity);
    }
}

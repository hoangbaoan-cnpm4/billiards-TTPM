using Billiards.Web.Services;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Billiards.Web.Pages.Management.Analytics;

public class IndexModel : PageModel
{
    private readonly IAnalyticsService _analyticsService;

    public IndexModel(IAnalyticsService analyticsService)
    {
        _analyticsService = analyticsService;
    }

    public DashboardAnalytics Analytics { get; private set; } = null!;

    public async Task OnGetAsync()
    {
        Analytics = await _analyticsService.GetDashboardDataAsync();
    }
}

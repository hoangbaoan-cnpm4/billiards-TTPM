using Billiards.Web.Services;

namespace Billiards.Tests.Services;

public sealed class TournamentTimeZoneTests
{
    [Fact]
    public void Conversion_UsesConfiguredZoneInsteadOfServerLocalZone()
    {
        var zone = TimeZoneInfo.CreateCustomTimeZone("Tournament-UTC+7", TimeSpan.FromHours(7), "UTC+7", "UTC+7");
        var service = new TournamentTimeZone(zone);
        var formValue = new DateTime(2026, 8, 10, 9, 0, 0, DateTimeKind.Unspecified);

        var utc = service.ToUtc(formValue);

        Assert.Equal(new DateTime(2026, 8, 10, 2, 0, 0, DateTimeKind.Utc), utc);
        Assert.Equal(formValue, service.ToLocal(utc));
    }
}

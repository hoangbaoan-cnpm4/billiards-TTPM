namespace Billiards.Web.Services;

public sealed class TournamentTimeZone
{
    public const string DefaultTimeZoneId = "Asia/Bangkok";

    public TournamentTimeZone(IConfiguration configuration)
        : this(TimeZoneInfo.FindSystemTimeZoneById(
            configuration["Scheduling:TimeZoneId"] ?? DefaultTimeZoneId))
    {
    }

    public TournamentTimeZone(TimeZoneInfo timeZone)
    {
        TimeZone = timeZone ?? throw new ArgumentNullException(nameof(timeZone));
    }

    public TimeZoneInfo TimeZone { get; }

    public DateTime ToLocal(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), TimeZone);

    public DateTime ToUtc(DateTime local)
    {
        var unspecified = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        if (TimeZone.IsInvalidTime(unspecified))
            throw new ArgumentException("Thời gian đã chọn không tồn tại trong múi giờ của giải đấu.", nameof(local));
        if (TimeZone.IsAmbiguousTime(unspecified))
            throw new ArgumentException("Thời gian đã chọn bị nhập nhằng trong múi giờ của giải đấu.", nameof(local));
        return TimeZoneInfo.ConvertTimeToUtc(unspecified, TimeZone);
    }
}

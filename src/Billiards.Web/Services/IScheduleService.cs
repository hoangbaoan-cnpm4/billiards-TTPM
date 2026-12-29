namespace Billiards.Web.Services;

public interface IScheduleService
{
    Task<IReadOnlyList<ScheduleConflict>> ValidateAsync(
        int tournamentId,
        IEnumerable<MatchScheduleUpdate> updates,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ScheduleConflict>> ApplyAsync(
        int tournamentId,
        IEnumerable<MatchScheduleUpdate> updates,
        CancellationToken cancellationToken = default);
}

public sealed record MatchScheduleUpdate(
    int MatchId,
    DateTime? ScheduledTimeUtc,
    string? TableName);

public sealed record ScheduleConflict(
    string Code,
    int MatchId,
    int? OtherMatchId,
    string Message);

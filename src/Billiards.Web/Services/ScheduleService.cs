using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Billiards.Web.Services;

public sealed class ScheduleService : IScheduleService
{
    private const int DefaultMatchDurationMinutes = 60;
    private readonly AppDbContext _context;

    public ScheduleService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<ScheduleConflict>> ValidateAsync(
        int tournamentId,
        IEnumerable<MatchScheduleUpdate> updates,
        CancellationToken cancellationToken = default)
    {
        var updateList = NormalizeUpdates(updates);
        var matches = await LoadMatchesAsync(tournamentId, cancellationToken);
        ApplyToDetachedMatches(matches, updateList);
        return Validate(matches);
    }

    public async Task<IReadOnlyList<ScheduleConflict>> ApplyAsync(
        int tournamentId,
        IEnumerable<MatchScheduleUpdate> updates,
        CancellationToken cancellationToken = default)
    {
        var updateList = NormalizeUpdates(updates);
        var detachedMatches = await LoadMatchesAsync(tournamentId, cancellationToken);
        ApplyToDetachedMatches(detachedMatches, updateList);
        var conflicts = Validate(detachedMatches);
        if (conflicts.Count > 0)
        {
            return conflicts;
        }

        var updateByMatchId = updateList.ToDictionary(update => update.MatchId);
        var matchIds = updateByMatchId.Keys.ToList();
        var trackedMatches = await _context.Matches
            .Where(match => match.TournamentId == tournamentId && matchIds.Contains(match.Id))
            .ToListAsync(cancellationToken);
        if (trackedMatches.Count != matchIds.Count)
        {
            throw new InvalidOperationException("Danh sách lịch chứa trận không thuộc giải đấu hiện tại.");
        }

        foreach (var match in trackedMatches)
        {
            var update = updateByMatchId[match.Id];
            match.ScheduledTimeUtc = NormalizeUtc(update.ScheduledTimeUtc);
            match.TableName = NormalizeTableName(update.TableName);
        }

        await _context.SaveChangesAsync(cancellationToken);
        return Array.Empty<ScheduleConflict>();
    }

    private async Task<List<Match>> LoadMatchesAsync(int tournamentId, CancellationToken cancellationToken) =>
        await _context.Matches
            .AsNoTracking()
            .Include(match => match.Stage)
            .Include(match => match.Player1).ThenInclude(entrant => entrant!.Members)
            .Include(match => match.Player2).ThenInclude(entrant => entrant!.Members)
            .Where(match => match.TournamentId == tournamentId)
            .ToListAsync(cancellationToken);

    private static List<MatchScheduleUpdate> NormalizeUpdates(IEnumerable<MatchScheduleUpdate> updates)
    {
        var updateList = updates.ToList();
        if (updateList.Select(update => update.MatchId).Distinct().Count() != updateList.Count)
            throw new InvalidOperationException("Một trận chỉ được xuất hiện một lần trong yêu cầu xếp lịch.");
        return updateList;
    }

    private static void ApplyToDetachedMatches(
        IReadOnlyCollection<Match> matches,
        IReadOnlyCollection<MatchScheduleUpdate> updates)
    {
        var matchById = matches.ToDictionary(match => match.Id);
        foreach (var update in updates)
        {
            if (!matchById.TryGetValue(update.MatchId, out var match))
                throw new InvalidOperationException("Danh sách lịch chứa trận không thuộc giải đấu hiện tại.");

            match.ScheduledTimeUtc = NormalizeUtc(update.ScheduledTimeUtc);
            match.TableName = NormalizeTableName(update.TableName);
        }
    }

    private static IReadOnlyList<ScheduleConflict> Validate(IReadOnlyCollection<Match> matches)
    {
        var conflicts = new List<ScheduleConflict>();
        var activeMatches = matches
            .Where(match => match.ScheduledTimeUtc.HasValue && IsActiveForResourceValidation(match))
            .OrderBy(match => match.ScheduledTimeUtc)
            .ThenBy(match => match.Id)
            .ToList();

        for (var leftIndex = 0; leftIndex < activeMatches.Count; leftIndex++)
        {
            var left = activeMatches[leftIndex];
            var leftEnd = GetEnd(left);
            for (var rightIndex = leftIndex + 1; rightIndex < activeMatches.Count; rightIndex++)
            {
                var right = activeMatches[rightIndex];
                if (right.ScheduledTimeUtc >= leftEnd)
                {
                    break;
                }

                if (!Overlaps(left, right))
                {
                    continue;
                }

                if (UsesSameTable(left, right))
                {
                    conflicts.Add(new ScheduleConflict(
                        "TABLE_OVERLAP",
                        left.Id,
                        right.Id,
                        $"Trận {left.Id} và trận {right.Id} bị trùng thời gian trên cùng bàn."));
                }

                if (SharesParticipant(left, right))
                {
                    conflicts.Add(new ScheduleConflict(
                        "PARTICIPANT_OVERLAP",
                        left.Id,
                        right.Id,
                        $"Trận {left.Id} và trận {right.Id} bị trùng thời gian của cùng đấu thủ."));
                }
            }
        }

        var matchById = matches.ToDictionary(match => match.Id);
        foreach (var source in matches.Where(match =>
                     match.NextMatchId.HasValue || match.NextLoserMatchId.HasValue))
        {
            ValidateDependency(source, source.NextMatchId, matchById, conflicts);
            if (source.NextLoserMatchId != source.NextMatchId)
            {
                ValidateDependency(source, source.NextLoserMatchId, matchById, conflicts);
            }
        }

        return conflicts
            .DistinctBy(conflict => (conflict.Code, conflict.MatchId, conflict.OtherMatchId))
            .ToList();
    }

    private static void ValidateDependency(
        Match source,
        int? targetId,
        IReadOnlyDictionary<int, Match> matchById,
        ICollection<ScheduleConflict> conflicts)
    {
        if (!targetId.HasValue || !matchById.TryGetValue(targetId.Value, out var target) ||
            !target.ScheduledTimeUtc.HasValue || IsFinal(source.Status))
        {
            return;
        }

        if (!source.ScheduledTimeUtc.HasValue)
        {
            conflicts.Add(new ScheduleConflict(
                "DEPENDENCY_UNSCHEDULED",
                target.Id,
                source.Id,
                $"Trận {target.Id} đã được xếp lịch trước khi trận nguồn {source.Id} có lịch."));
            return;
        }

        if (target.ScheduledTimeUtc < GetEnd(source))
        {
            conflicts.Add(new ScheduleConflict(
                "DEPENDENCY_ORDER",
                target.Id,
                source.Id,
                $"Trận {target.Id} phải bắt đầu sau khi trận nguồn {source.Id} dự kiến kết thúc."));
        }
    }

    private static bool UsesSameTable(Match left, Match right)
    {
        if (left.TableId.HasValue && right.TableId.HasValue)
        {
            return left.TableId == right.TableId;
        }

        var leftName = NormalizeTableName(left.TableName);
        var rightName = NormalizeTableName(right.TableName);
        return leftName is not null && rightName is not null &&
               string.Equals(leftName, rightName, StringComparison.OrdinalIgnoreCase);
    }

    private static bool SharesParticipant(Match left, Match right)
    {
        var leftEntrants = new[] { left.Player1Id, left.Player2Id }
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .ToHashSet();
        var rightEntrants = new[] { right.Player1Id, right.Player2Id }
            .Where(id => id.HasValue)
            .Select(id => id!.Value);
        if (rightEntrants.Any(leftEntrants.Contains))
        {
            return true;
        }

        var leftAthletes = GetAthleteIds(left);
        return GetAthleteIds(right).Any(leftAthletes.Contains);
    }

    private static HashSet<Guid> GetAthleteIds(Match match) =>
        new[] { match.Player1, match.Player2 }
            .Where(entrant => entrant is not null)
            .SelectMany(entrant => entrant!.Members)
            .Select(member => member.AthleteId)
            .ToHashSet();

    private static bool Overlaps(Match left, Match right) =>
        left.ScheduledTimeUtc < GetEnd(right) && right.ScheduledTimeUtc < GetEnd(left);

    private static DateTime GetEnd(Match match) =>
        match.ScheduledTimeUtc!.Value.AddMinutes(
            match.Stage.ExpectedMatchDurationMinutes is > 0
                ? match.Stage.ExpectedMatchDurationMinutes.Value
                : DefaultMatchDurationMinutes);

    private static bool IsActiveForResourceValidation(Match match) =>
        match.Status is MatchStatus.Scheduled or MatchStatus.InProgress or MatchStatus.AwaitingConfirmation;

    private static bool IsFinal(MatchStatus status) =>
        status is MatchStatus.Confirmed or MatchStatus.Completed or MatchStatus.Walkover or MatchStatus.Cancelled;

    private static DateTime? NormalizeUtc(DateTime? value)
    {
        if (!value.HasValue) return null;
        return value.Value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.Value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value.Value, DateTimeKind.Utc)
        };
    }

    private static string? NormalizeTableName(string? tableName) =>
        string.IsNullOrWhiteSpace(tableName) ? null : tableName.Trim();
}

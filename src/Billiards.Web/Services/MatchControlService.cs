using System.Text.Json;
using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace Billiards.Web.Services;

public sealed class MatchControlService : IMatchControlService
{
    private readonly AppDbContext _context;
    private readonly IRatingService _ratingService;
    private readonly IMatchRulesSnapshotService _rulesSnapshotService;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public MatchControlService(
        AppDbContext context,
        IRatingService ratingService,
        IMatchRulesSnapshotService rulesSnapshotService,
        IHttpContextAccessor httpContextAccessor)
    {
        _context = context;
        _ratingService = ratingService;
        _rulesSnapshotService = rulesSnapshotService;
        _httpContextAccessor = httpContextAccessor;
    }

    public async Task<MatchControlResult> StartAsync(int matchId, int version)
    {
        var match = await _context.Matches.FindAsync(matchId);
        var validation = ValidateVersionAndStatus(match, version, MatchStatus.Scheduled);
        if (validation is not null)
        {
            return validation;
        }

        if (!match!.Player1Id.HasValue || !match.Player2Id.HasValue)
        {
            return Failure("Không thể bắt đầu khi chưa đủ hai vận động viên.", match);
        }

        try
        {
            await _rulesSnapshotService.EnsureReadyAsync(match);
        }
        catch (InvalidOperationException exception)
        {
            return Failure(exception.Message, match);
        }

        var previousStatus = match.Status;
        match.Status = MatchStatus.InProgress;
        match.StartedAtUtc = DateTime.UtcNow;
        match.Version++;
        AddAudit(match, "MatchStarted", new { status = previousStatus.ToString() }, new { status = match.Status.ToString() });

        return await SaveAsync(match);
    }

    public async Task<MatchControlResult> RecordRackAsync(
        int matchId,
        int winnerEntrantId,
        int version,
        int? firstBreakerEntrantId = null)
    {
        var match = await _context.Matches
            .Include(m => m.Stage)
            .Include(m => m.Racks)
            .FirstOrDefaultAsync(m => m.Id == matchId);
        var validation = ValidateVersionAndStatus(match, version, MatchStatus.InProgress);
        if (validation is not null)
        {
            return validation;
        }

        if (winnerEntrantId != match!.Player1Id && winnerEntrantId != match.Player2Id)
        {
            return Failure("Người thắng rack phải là một trong hai bên thi đấu.", match);
        }

        var breakerEntrantId = DetermineBreaker(match, firstBreakerEntrantId);
        if (breakerEntrantId != match.Player1Id && breakerEntrantId != match.Player2Id)
        {
            return Failure("Phải chọn người phá rack đầu trong hai bên thi đấu.", match);
        }

        try
        {
            await _rulesSnapshotService.EnsureReadyAsync(match);
        }
        catch (InvalidOperationException exception)
        {
            return Failure(exception.Message, match);
        }

        await using var transaction = _context.Database.IsRelational()
            ? await _context.Database.BeginTransactionAsync()
            : null;

        try
        {
            var previousScore = new
            {
                player1 = match.Player1Score,
                player2 = match.Player2Score,
                player1Actual = match.Player1ActualRacks,
                player2Actual = match.Player2ActualRacks,
                status = match.Status.ToString()
            };

            var sequence = match.Racks.Count == 0 ? 1 : match.Racks.Max(rack => rack.Sequence) + 1;
            var rack = new MatchRack
            {
                MatchId = match.Id,
                Sequence = sequence,
                WinnerEntrantId = winnerEntrantId,
                BreakerEntrantId = breakerEntrantId,
                CreatedByUserId = CurrentUserId(),
                CreatedAtUtc = DateTime.UtcNow
            };
            match.Racks.Add(rack);

            SynchronizeScoresFromRackHistory(match);
            var matchEnded = TryFinishMatch(match);
            match.Version++;
            AddAudit(match, "MatchRackRecorded", previousScore, new
            {
                rack.Sequence,
                rack.WinnerEntrantId,
                rack.BreakerEntrantId,
                player1 = match.Player1Score,
                player2 = match.Player2Score,
                player1Actual = match.Player1ActualRacks,
                player2Actual = match.Player2ActualRacks,
                status = match.Status.ToString()
            });

            var saveResult = await SaveAsync(match, matchEnded);
            if (!saveResult.Success)
            {
                if (transaction is not null) await transaction.RollbackAsync();
                return saveResult;
            }

            if (transaction is not null) await transaction.CommitAsync();
            return saveResult;
        }
        catch (DbUpdateConcurrencyException)
        {
            if (transaction is not null) await transaction.RollbackAsync();
            return ConcurrencyFailure(match);
        }
    }

    public async Task<MatchControlResult> UndoLastRackAsync(int matchId, string reason, int version)
    {
        var match = await _context.Matches
            .Include(candidate => candidate.Racks)
            .FirstOrDefaultAsync(candidate => candidate.Id == matchId);
        var validation = ValidateVersionAndStatus(match, version, MatchStatus.InProgress, MatchStatus.AwaitingConfirmation);
        if (validation is not null)
        {
            return validation;
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            return Failure("Bắt buộc nhập lý do hoàn tác rack.", match);
        }

        var lastRack = match!.Racks
            .Where(rack => !rack.IsVoided)
            .OrderByDescending(rack => rack.Sequence)
            .FirstOrDefault();
        if (lastRack is null)
        {
            return Failure("Trận đấu chưa có rack nào để hoàn tác.", match);
        }

        await using var transaction = _context.Database.IsRelational()
            ? await _context.Database.BeginTransactionAsync()
            : null;

        try
        {
            var previousScore = new
            {
                player1 = match.Player1Score,
                player2 = match.Player2Score,
                player1Actual = match.Player1ActualRacks,
                player2Actual = match.Player2ActualRacks,
                status = match.Status.ToString()
            };

            lastRack.IsVoided = true;
            lastRack.VoidedAtUtc = DateTime.UtcNow;
            lastRack.VoidedByUserId = CurrentUserId();
            lastRack.VoidReason = reason.Trim();

            SynchronizeScoresFromRackHistory(match);
            match.Status = MatchStatus.InProgress;
            match.WinnerId = null;
            match.CompletedAtUtc = null;
            match.Version++;
            AddAudit(match, "MatchRackVoided", previousScore, new
            {
                lastRack.Sequence,
                reason = lastRack.VoidReason,
                player1 = match.Player1Score,
                player2 = match.Player2Score,
                player1Actual = match.Player1ActualRacks,
                player2Actual = match.Player2ActualRacks,
                status = match.Status.ToString()
            });

            var saveResult = await SaveAsync(match);
            if (!saveResult.Success)
            {
                if (transaction is not null) await transaction.RollbackAsync();
                return saveResult;
            }

            if (transaction is not null) await transaction.CommitAsync();
            return saveResult;
        }
        catch (DbUpdateConcurrencyException)
        {
            if (transaction is not null) await transaction.RollbackAsync();
            return ConcurrencyFailure(match);
        }
    }

    public async Task<MatchControlResult> UpdateStatsAsync(
        int matchId,
        int player1BreakAndRunDelta,
        int player2BreakAndRunDelta,
        int player1TimeoutDelta,
        int player2TimeoutDelta,
        int version)
    {
        var match = await _context.Matches.FindAsync(matchId);
        var validation = ValidateVersionAndStatus(match, version, MatchStatus.InProgress);
        if (validation is not null)
        {
            return validation;
        }

        if (!AreUnitAdjustments(player1BreakAndRunDelta, player2BreakAndRunDelta, player1TimeoutDelta, player2TimeoutDelta))
        {
            return Failure("Mỗi lần chỉ được điều chỉnh một chỉ số với giá trị một đơn vị.", match);
        }

        var nextPlayer1BreakAndRun = match!.Player1BreakAndRun + player1BreakAndRunDelta;
        var nextPlayer2BreakAndRun = match.Player2BreakAndRun + player2BreakAndRunDelta;
        var nextPlayer1Timeouts = match.Player1Timeouts + player1TimeoutDelta;
        var nextPlayer2Timeouts = match.Player2Timeouts + player2TimeoutDelta;
        if (nextPlayer1BreakAndRun < 0 || nextPlayer2BreakAndRun < 0 || nextPlayer1Timeouts < 0 || nextPlayer2Timeouts < 0)
        {
            return Failure("Chỉ số thống kê không thể âm.", match);
        }

        var oldStats = new { p1Br = match.Player1BreakAndRun, p2Br = match.Player2BreakAndRun, p1To = match.Player1Timeouts, p2To = match.Player2Timeouts };
        match.Player1BreakAndRun = nextPlayer1BreakAndRun;
        match.Player2BreakAndRun = nextPlayer2BreakAndRun;
        match.Player1Timeouts = nextPlayer1Timeouts;
        match.Player2Timeouts = nextPlayer2Timeouts;
        match.Version++;
        AddAudit(match, "MatchStatsUpdated", oldStats, new { p1Br = match.Player1BreakAndRun, p2Br = match.Player2BreakAndRun, p1To = match.Player1Timeouts, p2To = match.Player2Timeouts });

        return await SaveAsync(match);
    }

    public async Task<MatchControlResult> UpdateTableNameAsync(int matchId, string? tableName, int version)
    {
        var match = await _context.Matches.FindAsync(matchId);
        if (match is null)
        {
            return Failure("Không tìm thấy trận đấu.");
        }

        if (match.Version != version)
        {
            return ConcurrencyFailure(match);
        }

        if (match.Status is not (MatchStatus.Scheduled or MatchStatus.InProgress))
        {
            return Failure("Chỉ có thể đổi bàn khi trận chưa chờ xác nhận hoặc đã kết thúc.", match);
        }

        var normalizedTableName = string.IsNullOrWhiteSpace(tableName) ? null : tableName.Trim();
        if (normalizedTableName?.Length > 50)
        {
            return Failure("Tên bàn không được dài quá 50 ký tự.", match);
        }

        var oldTableName = match.TableName;
        match.TableName = normalizedTableName;
        match.Version++;
        AddAudit(match, "MatchTableUpdated", new { tableName = oldTableName }, new { tableName = match.TableName });

        return await SaveAsync(match);
    }

    public async Task<MatchControlResult> EndAsync(int matchId, int version)
    {
        var match = await _context.Matches.Include(m => m.Stage).FirstOrDefaultAsync(m => m.Id == matchId);
        var validation = ValidateVersionAndStatus(match, version, MatchStatus.InProgress);
        if (validation is not null)
        {
            return validation;
        }

        if (!TryFinishMatch(match!))
        {
            return Failure("Không thể kết thúc trước khi một vận động viên đạt mức chạm.", match);
        }

        match!.Version++;
        AddAudit(match, "MatchEnded", new { status = MatchStatus.InProgress.ToString() }, new
        {
            status = match.Status.ToString(),
            player1 = match.Player1Score,
            player2 = match.Player2Score,
            winnerId = match.WinnerId
        });

        return await SaveAsync(match, matchEnded: true);
    }

    public async Task<MatchControlResult> WalkoverAsync(int matchId, int winnerEntrantId, int version)
    {
        var match = await _context.Matches.FindAsync(matchId);
        var validation = ValidateVersionAndStatus(match, version, MatchStatus.Scheduled, MatchStatus.InProgress);
        if (validation is not null)
        {
            return validation;
        }

        if (winnerEntrantId != match!.Player1Id && winnerEntrantId != match.Player2Id)
        {
            return Failure("Người thắng walkover phải là một trong hai vận động viên của trận.", match);
        }

        await using var transaction = _context.Database.IsRelational()
            ? await _context.Database.BeginTransactionAsync()
            : null;

        var previousStatus = match.Status;
        match.Status = MatchStatus.Walkover;
        match.CompletedAtUtc = DateTime.UtcNow;
        match.WinnerId = winnerEntrantId;
        await AdvanceWinnerAsync(match);
        match.Version++;
        AddAudit(match, "MatchWalkover", new { status = previousStatus.ToString() }, new
        {
            status = match.Status.ToString(),
            winnerId = match.WinnerId
        });

        var saveResult = await SaveAsync(match, matchEnded: true);
        if (!saveResult.Success)
        {
            if (transaction is not null) await transaction.RollbackAsync();
            return saveResult;
        }

        if (transaction is not null) await transaction.CommitAsync();
        return saveResult;
    }

    public async Task<MatchControlResult> ConfirmAsync(int matchId, int version)
    {
        var match = await _context.Matches.FindAsync(matchId);
        var validation = ValidateVersionAndStatus(match, version, MatchStatus.AwaitingConfirmation);
        if (validation is not null)
        {
            return validation;
        }

        if (!match!.WinnerId.HasValue || (match.WinnerId != match.Player1Id && match.WinnerId != match.Player2Id))
        {
            return Failure("Kết quả không có người thắng hợp lệ.", match);
        }

        await using var transaction = _context.Database.IsRelational()
            ? await _context.Database.BeginTransactionAsync()
            : null;

        try
        {
            match.Status = MatchStatus.Confirmed;
            await AdvanceWinnerAsync(match);
            match.Version++;
            AddAudit(match, "MatchConfirmed", new { status = MatchStatus.AwaitingConfirmation.ToString() }, new
            {
                status = match.Status.ToString(),
                winnerId = match.WinnerId
            });

            var saveResult = await SaveAsync(match);
            if (!saveResult.Success)
            {
                if (transaction is not null)
                {
                    await transaction.RollbackAsync();
                }
                return saveResult;
            }

            await _ratingService.CalculateAndApplyRatingAsync(matchId);
            if (transaction is not null)
            {
                await transaction.CommitAsync();
            }

            return saveResult;
        }
        catch
        {
            if (transaction is not null)
            {
                await transaction.RollbackAsync();
            }
            throw;
        }
    }

    public async Task<MatchControlResult> ReopenAsync(int matchId, string reason, int version)
    {
        var match = await _context.Matches.FindAsync(matchId);
        var validation = ValidateVersionAndStatus(match, version, MatchStatus.Confirmed);
        if (validation is not null)
        {
            return validation;
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            return Failure("Bắt buộc nhập lý do mở lại trận đấu.", match);
        }

        await using var transaction = _context.Database.IsRelational()
            ? await _context.Database.BeginTransactionAsync()
            : null;

        try
        {
            if (await HasStartedDependentMatchAsync(match!))
            {
                if (transaction is not null) await transaction.RollbackAsync();
                return Failure("Không thể mở lại vì một trận đấu phụ thuộc đã bắt đầu.", match);
            }

            var ratingResult = await _ratingService.PrepareRevertLatestAsync(matchId);
            if (!ratingResult.Success)
            {
                if (transaction is not null) await transaction.RollbackAsync();
                return Failure(ratingResult.ErrorMessage ?? "Không thể hoàn tác rating của trận đấu.", match);
            }

            var previousResult = new
            {
                status = match!.Status.ToString(),
                match.WinnerId,
                match.Player1Score,
                match.Player2Score,
                ratingReverted = ratingResult.HasTransactions
            };

            await UndoAdvanceWinnerAsync(match);
            match.Status = MatchStatus.InProgress;
            match.WinnerId = null;
            match.CompletedAtUtc = null;
            match.Version++;
            AddAudit(match, "MatchReopened", previousResult, new
            {
                status = match.Status.ToString(),
                winnerId = (int?)null,
                match.Player1Score,
                match.Player2Score
            }, reason.Trim());

            var saveResult = await SaveAsync(match);
            if (!saveResult.Success)
            {
                if (transaction is not null) await transaction.RollbackAsync();
                return saveResult;
            }

            if (transaction is not null) await transaction.CommitAsync();
            return saveResult;
        }
        catch (DbUpdateConcurrencyException)
        {
            if (transaction is not null) await transaction.RollbackAsync();
            return ConcurrencyFailure(match);
        }
        catch
        {
            if (transaction is not null) await transaction.RollbackAsync();
            throw;
        }
    }

    private MatchControlResult? ValidateVersionAndStatus(Match? match, int version, params MatchStatus[] permittedStatuses)
    {
        if (match is null)
        {
            return Failure("Không tìm thấy trận đấu.");
        }

        if (match.Version != version)
        {
            return ConcurrencyFailure(match);
        }

        if (!permittedStatuses.Contains(match.Status))
        {
            return Failure("Thao tác không hợp lệ với trạng thái trận đấu hiện tại.", match);
        }

        return null;
    }

    private static bool AreUnitAdjustments(params int[] deltas) =>
        deltas.Count(delta => delta != 0) == 1 && deltas.All(delta => delta is -1 or 0 or 1);

    private static void SynchronizeScoresFromRackHistory(Match match)
    {
        var activeRacks = match.Racks.Where(rack => !rack.IsVoided).ToList();
        if (activeRacks.Any(rack => rack.WinnerEntrantId != match.Player1Id && rack.WinnerEntrantId != match.Player2Id))
        {
            throw new InvalidOperationException("Lịch sử rack chứa bên thắng không thuộc trận đấu.");
        }

        match.Player1ActualRacks = activeRacks.Count(rack => rack.WinnerEntrantId == match.Player1Id);
        match.Player2ActualRacks = activeRacks.Count(rack => rack.WinnerEntrantId == match.Player2Id);
        match.Player1Score = match.Player1HandicapRacks + match.Player1ActualRacks;
        match.Player2Score = match.Player2HandicapRacks + match.Player2ActualRacks;
    }

    private static bool TryFinishMatch(Match match)
    {
        if (match.RaceTo <= 0)
        {
            return false;
        }

        var difference = match.Player1Score - match.Player2Score;
        var maxRace = Math.Max(match.MaxRace, match.RaceTo);
        var player1ReachedTarget = match.WinByTwo
            ? match.Player1Score >= match.RaceTo &&
              (difference >= 2 || (match.Player1Score >= maxRace && difference > 0))
            : match.Player1Score >= match.RaceTo;
        var player2ReachedTarget = match.WinByTwo
            ? match.Player2Score >= match.RaceTo &&
              (difference <= -2 || (match.Player2Score >= maxRace && difference < 0))
            : match.Player2Score >= match.RaceTo;
        if (player1ReachedTarget == player2ReachedTarget)
        {
            return false;
        }

        match.Status = MatchStatus.AwaitingConfirmation;
        match.CompletedAtUtc = DateTime.UtcNow;
        match.WinnerId = player1ReachedTarget ? match.Player1Id : match.Player2Id;
        return true;
    }

    private static int? DetermineBreaker(Match match, int? firstBreakerEntrantId)
    {
        var previousRack = match.Racks
            .Where(rack => !rack.IsVoided)
            .OrderByDescending(rack => rack.Sequence)
            .FirstOrDefault();
        if (previousRack is null)
        {
            return firstBreakerEntrantId;
        }

        return match.BreakRule switch
        {
            BreakRule.WinnerBreaks => previousRack.WinnerEntrantId,
            BreakRule.LoserBreaks => previousRack.WinnerEntrantId == match.Player1Id ? match.Player2Id : match.Player1Id,
            BreakRule.AlternateBreaks => previousRack.BreakerEntrantId == match.Player1Id ? match.Player2Id : match.Player1Id,
            _ => match.Player1Id
        };
    }

    private async Task AdvanceWinnerAsync(Match match)
    {
        if (!match.WinnerId.HasValue)
        {
            return;
        }

        if (match.BracketNode == "GF-1" && match.WinnerId == match.Player1Id)
        {
            if (match.NextMatchId.HasValue)
            {
                var grandFinalReset = await _context.Matches.FindAsync(match.NextMatchId.Value);
                if (grandFinalReset?.BracketNode == "GF-2")
                {
                    grandFinalReset.Status = MatchStatus.Cancelled;
                    grandFinalReset.Player1Id = null;
                    grandFinalReset.Player2Id = null;
                }
            }
            return;
        }

        if (match.NextMatchId.HasValue)
        {
            var nextMatch = await _context.Matches.FindAsync(match.NextMatchId.Value);
            if (nextMatch is not null)
            {
                if (match.IsNextMatchPlayer1)
                {
                    nextMatch.Player1Id = match.WinnerId;
                }
                else
                {
                    nextMatch.Player2Id = match.WinnerId;
                }

                await ApplyRulesIfReadyAsync(nextMatch);
            }
        }

        var loserId = match.WinnerId == match.Player1Id ? match.Player2Id : match.Player1Id;
        if (loserId.HasValue && match.NextLoserMatchId.HasValue)
        {
            var nextLoserMatch = await _context.Matches.FindAsync(match.NextLoserMatchId.Value);
            if (nextLoserMatch is not null)
            {
                if (match.IsNextLoserMatchPlayer1)
                {
                    nextLoserMatch.Player1Id = loserId;
                }
                else
                {
                    nextLoserMatch.Player2Id = loserId;
                }

                await ApplyRulesIfReadyAsync(nextLoserMatch);
            }
        }

        await ResolveDependentByesAsync(match);
    }

    private async Task ApplyRulesIfReadyAsync(Match match)
    {
        if (match.Status != MatchStatus.Scheduled ||
            !match.Player1Id.HasValue ||
            !match.Player2Id.HasValue)
        {
            return;
        }

        var stage = match.Stage ?? await _context.TournamentStages.FindAsync(match.StageId);
        if (stage is null)
        {
            return;
        }

        match.HandicapSnapshotApplied = false;
        await _rulesSnapshotService.ApplyAsync([match], stage);
    }

    private async Task ResolveDependentByesAsync(Match source)
    {
        var dependentIds = new[] { source.NextMatchId, source.NextLoserMatchId }
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();

        foreach (var dependentId in dependentIds)
        {
            var dependent = await _context.Matches.FindAsync(dependentId);
            if (dependent is null || dependent.Status != MatchStatus.Scheduled)
            {
                continue;
            }

            var feeders = await _context.Matches
                .Where(candidate => candidate.NextMatchId == dependentId || candidate.NextLoserMatchId == dependentId)
                .ToListAsync();
            var player1Resolved = IsDependentSlotResolved(dependent, feeders, player1Slot: true);
            var player2Resolved = IsDependentSlotResolved(dependent, feeders, player1Slot: false);
            if (!player1Resolved || !player2Resolved)
            {
                continue;
            }

            if (dependent.Player1Id.HasValue ^ dependent.Player2Id.HasValue)
            {
                dependent.Status = MatchStatus.Walkover;
                dependent.WinnerId = dependent.Player1Id ?? dependent.Player2Id;
                dependent.CompletedAtUtc = DateTime.UtcNow;
                dependent.Version++;
                AddAudit(dependent, "MatchAutoWalkover", new { status = MatchStatus.Scheduled.ToString() }, new
                {
                    status = dependent.Status.ToString(),
                    winnerId = dependent.WinnerId,
                    reason = "BYE"
                });
                await AdvanceWinnerAsync(dependent);
            }
            else if (!dependent.Player1Id.HasValue && !dependent.Player2Id.HasValue)
            {
                dependent.Status = MatchStatus.Cancelled;
                dependent.CompletedAtUtc = DateTime.UtcNow;
                dependent.Version++;
                AddAudit(dependent, "MatchAutoCancelled", new { status = MatchStatus.Scheduled.ToString() }, new
                {
                    status = dependent.Status.ToString(),
                    reason = "EMPTY_BYE_PATH"
                });
                await ResolveDependentByesAsync(dependent);
            }
        }
    }

    private static bool IsDependentSlotResolved(
        Match dependent,
        IReadOnlyCollection<Match> feeders,
        bool player1Slot)
    {
        if (player1Slot ? dependent.Player1Id.HasValue : dependent.Player2Id.HasValue)
        {
            return true;
        }

        var slotFeeders = feeders.Where(source =>
                (source.NextMatchId == dependent.Id && source.IsNextMatchPlayer1 == player1Slot) ||
                (source.NextLoserMatchId == dependent.Id && source.IsNextLoserMatchPlayer1 == player1Slot))
            .ToList();
        return slotFeeders.Count > 0 && slotFeeders.All(source =>
            source.Status is MatchStatus.Confirmed or MatchStatus.Completed or MatchStatus.Walkover or MatchStatus.Cancelled);
    }

    private async Task<bool> HasStartedDependentMatchAsync(Match match)
    {
        foreach (var nextMatchId in new[] { match.NextMatchId, match.NextLoserMatchId }.Where(id => id.HasValue))
        {
            var nextMatch = await _context.Matches.FindAsync(nextMatchId!.Value);
            if (nextMatch is not null && nextMatch.Status is not (MatchStatus.Scheduled or MatchStatus.Cancelled))
            {
                return true;
            }
        }

        return false;
    }

    private async Task UndoAdvanceWinnerAsync(Match match)
    {
        if (!match.WinnerId.HasValue)
        {
            return;
        }

        if (match.BracketNode == "GF-1" && match.WinnerId == match.Player1Id && match.NextMatchId.HasValue)
        {
            var grandFinalReset = await _context.Matches.FindAsync(match.NextMatchId.Value);
            if (grandFinalReset?.BracketNode == "GF-2")
            {
                grandFinalReset.Status = MatchStatus.Scheduled;
            }
        }

        if (match.NextMatchId.HasValue)
        {
            var nextMatch = await _context.Matches.FindAsync(match.NextMatchId.Value);
            if (nextMatch is not null)
            {
                if (match.IsNextMatchPlayer1 && nextMatch.Player1Id == match.WinnerId) nextMatch.Player1Id = null;
                else if (!match.IsNextMatchPlayer1 && nextMatch.Player2Id == match.WinnerId) nextMatch.Player2Id = null;
            }
        }

        var loserId = match.WinnerId == match.Player1Id ? match.Player2Id : match.Player1Id;
        if (loserId.HasValue && match.NextLoserMatchId.HasValue)
        {
            var nextLoserMatch = await _context.Matches.FindAsync(match.NextLoserMatchId.Value);
            if (nextLoserMatch is not null)
            {
                if (match.IsNextLoserMatchPlayer1 && nextLoserMatch.Player1Id == loserId) nextLoserMatch.Player1Id = null;
                else if (!match.IsNextLoserMatchPlayer1 && nextLoserMatch.Player2Id == loserId) nextLoserMatch.Player2Id = null;
            }
        }
    }

    private async Task<MatchControlResult> SaveAsync(Match match, bool matchEnded = false)
    {
        try
        {
            await _context.SaveChangesAsync();
            return new MatchControlResult(true, Match: match, MatchEnded: matchEnded);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ConcurrencyFailure(match);
        }
    }

    private void AddAudit(Match match, string action, object oldValues, object newValues, string? reason = null)
    {
        var httpContext = _httpContextAccessor.HttpContext;
        _context.AuditLogs.Add(new AuditLog
        {
            Action = action,
            EntityType = nameof(Match),
            EntityId = match.Id.ToString(),
            OldValuesJson = JsonSerializer.Serialize(oldValues),
            NewValuesJson = JsonSerializer.Serialize(newValues),
            Reason = reason,
            UserId = CurrentUserId(),
            UserName = httpContext?.User.Identity?.Name ?? "System",
            IpAddress = httpContext?.Connection.RemoteIpAddress?.ToString(),
            UserAgent = httpContext?.Request.Headers.UserAgent.ToString(),
            CreatedAtUtc = DateTime.UtcNow
        });
    }

    private string? CurrentUserId() =>
        _httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);

    private static MatchControlResult ConcurrencyFailure(Match? match) =>
        new(
            false,
            "Trận đấu đang được cập nhật bởi thiết bị khác. Vui lòng tải lại trang.",
            match,
            RequiresReload: true,
            IsConcurrencyConflict: true);

    private static MatchControlResult Failure(string message, Match? match = null, bool requiresReload = false) =>
        new(false, message, match, RequiresReload: requiresReload);
}

using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Billiards.Web.Services;

public sealed class TournamentArchiveService : ITournamentArchiveService
{
    private readonly AppDbContext _context;
    private readonly IAuditLogService _auditLogService;

    public TournamentArchiveService(AppDbContext context, IAuditLogService auditLogService)
    {
        _context = context;
        _auditLogService = auditLogService;
    }

    public async Task<ArchiveResult> ArchiveAsync(
        int tournamentId,
        string userId,
        CancellationToken ct = default)
    {
        var tournament = await _context.Tournaments
            .SingleOrDefaultAsync(candidate => candidate.Id == tournamentId, ct);
        if (tournament is null)
            return new ArchiveResult(false, "Không tìm thấy giải đấu.");

        if (tournament.Status == TournamentStatus.InProgress)
            return new ArchiveResult(false, "Không thể lưu trữ giải đang diễn ra.");

        var hasActiveMatches = await _context.Matches.AnyAsync(
            match => match.TournamentId == tournamentId &&
                     (match.Status == MatchStatus.InProgress ||
                      match.Status == MatchStatus.AwaitingConfirmation),
            ct);
        if (hasActiveMatches)
            return new ArchiveResult(false, "Còn trận đấu chưa hoàn thành.");

        await using var transaction = _context.Database.IsRelational() &&
                                      _context.Database.CurrentTransaction is null
            ? await _context.Database.BeginTransactionAsync(ct)
            : null;

        tournament.StatusBeforeArchive = tournament.Status;
        tournament.DeletedAtUtc = DateTime.UtcNow;
        tournament.DeletedByUserId = userId;
        tournament.Status = TournamentStatus.Archived;

        try
        {
            await _context.SaveChangesAsync(ct);
            await _auditLogService.LogAsync(
                "TOURNAMENT_ARCHIVED",
                "Tournament",
                tournamentId.ToString(),
                $"User {userId} lưu trữ giải đấu {tournament.Name}.");
            if (transaction is not null) await transaction.CommitAsync(ct);
        }
        catch
        {
            if (transaction is not null) await transaction.RollbackAsync(ct);
            _context.ChangeTracker.Clear();
            throw;
        }

        return new ArchiveResult(true);
    }

    public async Task<ArchiveResult> RestoreAsync(
        int tournamentId,
        string userId,
        CancellationToken ct = default)
    {
        var tournament = await _context.Tournaments
            .IgnoreQueryFilters()
            .SingleOrDefaultAsync(candidate => candidate.Id == tournamentId, ct);
        if (tournament is null || tournament.DeletedAtUtc is null)
            return new ArchiveResult(false, "Không tìm thấy giải đấu đã lưu trữ.");

        await using var transaction = _context.Database.IsRelational() &&
                                      _context.Database.CurrentTransaction is null
            ? await _context.Database.BeginTransactionAsync(ct)
            : null;

        tournament.DeletedAtUtc = null;
        tournament.DeletedByUserId = null;
        tournament.Status = tournament.StatusBeforeArchive ?? TournamentStatus.Draft;
        tournament.StatusBeforeArchive = null;

        try
        {
            await _context.SaveChangesAsync(ct);
            await _auditLogService.LogAsync(
                "TOURNAMENT_RESTORED",
                "Tournament",
                tournamentId.ToString(),
                $"User {userId} khôi phục giải đấu {tournament.Name}.");
            if (transaction is not null) await transaction.CommitAsync(ct);
        }
        catch
        {
            if (transaction is not null) await transaction.RollbackAsync(ct);
            _context.ChangeTracker.Clear();
            throw;
        }

        return new ArchiveResult(true);
    }

    public async Task<IReadOnlyList<Tournament>> GetArchivedAsync(CancellationToken ct = default) =>
        await _context.Tournaments
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(tournament => tournament.DeletedAtUtc != null)
            .OrderByDescending(tournament => tournament.DeletedAtUtc)
            .ToListAsync(ct);
}

using Billiards.Web.Domain.Entities;

namespace Billiards.Web.Services;

public interface ITournamentArchiveService
{
    Task<ArchiveResult> ArchiveAsync(int tournamentId, string userId, CancellationToken ct = default);
    Task<ArchiveResult> RestoreAsync(int tournamentId, string userId, CancellationToken ct = default);
    Task<IReadOnlyList<Tournament>> GetArchivedAsync(CancellationToken ct = default);
}

public sealed record ArchiveResult(bool Success, string? ErrorMessage = null);

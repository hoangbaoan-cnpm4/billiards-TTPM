using Billiards.Web.Domain.Entities;

namespace Billiards.Web.Services;

public interface IMatchRulesSnapshotService
{
    Task ApplyAsync(IEnumerable<Match> matches, TournamentStage stage, CancellationToken cancellationToken = default);
    Task EnsureReadyAsync(Match match, CancellationToken cancellationToken = default);
}

using System.Collections.Generic;
using Billiards.Web.Domain.Entities;

namespace Billiards.Web.Services
{
    public interface ITournamentDrawService
    {
        Task<List<TournamentGroup>> GenerateGroupsAsync(int stageId, int numberOfGroups, List<TournamentEntrant> entrants);
        Task<List<Match>> GenerateRoundRobinMatchesAsync(int stageId);
        Task<List<Match>> GenerateLeagueMatchesAsync(int stageId, List<TournamentEntrant> participants);
        Task<List<Match>> GenerateSwissPairingsAsync(int stageId);
        Task<List<Match>> GenerateKnockoutBracketAsync(TournamentStage stage, List<TournamentEntrant> participants);
        Task<List<Match>> GenerateGroupToBracketAsync(int groupStageId, int knockoutStageId, int advancePerGroup, string? advanceFormat = null);
        Task<List<TournamentEntrant>> PairRandomDoublesAsync(int tournamentId);
    }
}

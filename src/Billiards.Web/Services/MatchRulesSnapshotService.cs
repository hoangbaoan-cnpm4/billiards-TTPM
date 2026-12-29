using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Billiards.Web.Services;

public sealed class MatchRulesSnapshotService : IMatchRulesSnapshotService
{
    public const string CurrentVersion = "MATCH_RULES_V1";

    private readonly AppDbContext _context;

    public MatchRulesSnapshotService(AppDbContext context)
    {
        _context = context;
    }

    public async Task ApplyAsync(
        IEnumerable<Match> matches,
        TournamentStage stage,
        CancellationToken cancellationToken = default)
    {
        if (stage.Race <= 0)
        {
            throw new InvalidOperationException("Mức chạm của vòng đấu phải lớn hơn 0.");
        }

        var matchList = matches.ToList();
        if (matchList.Count == 0)
        {
            return;
        }

        var entrantIds = matchList
            .SelectMany(match => new[] { match.Player1Id, match.Player2Id })
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();

        var tiers = await _context.TournamentEntrants
            .Where(entrant => entrantIds.Contains(entrant.Id))
            .ToDictionaryAsync(entrant => entrant.Id, entrant => entrant.FinalTier, cancellationToken);

        var rules = await _context.TierHandicapRules
            .Where(rule => rule.TournamentId == stage.TournamentId &&
                           (rule.StageId == null || rule.StageId == stage.Id))
            .ToListAsync(cancellationToken);

        foreach (var match in matchList)
        {
            ApplyRulesSnapshot(match, stage);
            ApplyHandicapSnapshot(match, tiers, rules, stage.Id, stage.UseTournamentHandicapMatrix);
        }
    }

    public async Task EnsureReadyAsync(Match match, CancellationToken cancellationToken = default)
    {
        var stage = match.Stage;
        if (stage is null)
        {
            stage = await _context.TournamentStages
                .SingleAsync(candidate => candidate.Id == match.StageId, cancellationToken);
            match.Stage = stage;
        }

        if (match.Status == MatchStatus.Scheduled)
        {
            match.HandicapSnapshotApplied = false;
        }

        await ApplyAsync([match], stage, cancellationToken);

        if (!match.Player1Id.HasValue || !match.Player2Id.HasValue)
        {
            throw new InvalidOperationException("Không thể khóa handicap khi trận chưa đủ hai bên thi đấu.");
        }
    }

    private static void ApplyRulesSnapshot(Match match, TournamentStage stage)
    {
        if (match.RaceTo > 0 && !string.IsNullOrWhiteSpace(match.RulesSnapshotVersion))
        {
            return;
        }

        var maxRace = stage.WinByTwo ? stage.MaxRace ?? stage.Race : stage.Race;
        if (maxRace < stage.Race)
        {
            throw new InvalidOperationException("MaxRace không được nhỏ hơn mức chạm.");
        }

        match.RaceTo = stage.Race;
        match.WinByTwo = stage.WinByTwo;
        match.MaxRace = maxRace;
        match.BreakRule = Enum.IsDefined(stage.BreakRule)
            ? stage.BreakRule
            : BreakRule.WinnerBreaks;
        match.RulesSnapshotVersion = CurrentVersion;
    }

    private static void ApplyHandicapSnapshot(
        Match match,
        IReadOnlyDictionary<int, int?> tiers,
        IReadOnlyCollection<TierHandicapRule> rules,
        int stageId,
        bool useHandicapMatrix)
    {
        if (match.HandicapSnapshotApplied || !match.Player1Id.HasValue || !match.Player2Id.HasValue)
        {
            return;
        }

        if (!useHandicapMatrix)
        {
            CompleteHandicapSnapshot(match, 0, 0);
            return;
        }

        if (!tiers.TryGetValue(match.Player1Id.Value, out var player1Tier) ||
            !tiers.TryGetValue(match.Player2Id.Value, out var player2Tier) ||
            !player1Tier.HasValue || !player2Tier.HasValue)
        {
            return;
        }

        if (player1Tier == player2Tier)
        {
            CompleteHandicapSnapshot(match, 0, 0);
            return;
        }

        var strongerTier = Math.Min(player1Tier.Value, player2Tier.Value);
        var weakerTier = Math.Max(player1Tier.Value, player2Tier.Value);
        var rule = rules
            .Where(candidate => candidate.StrongerTier == strongerTier && candidate.WeakerTier == weakerTier)
            .OrderByDescending(candidate => candidate.StageId == stageId)
            .FirstOrDefault();

        var handicap = rule?.HandicapRacks ?? 0;
        if (handicap < 0 || handicap >= match.RaceTo)
        {
            throw new InvalidOperationException($"Handicap {handicap} không hợp lệ với mức chạm {match.RaceTo}.");
        }

        CompleteHandicapSnapshot(
            match,
            player1Tier.Value == weakerTier ? handicap : 0,
            player2Tier.Value == weakerTier ? handicap : 0);
    }

    private static void CompleteHandicapSnapshot(Match match, int player1Handicap, int player2Handicap)
    {
        match.Player1HandicapRacks = player1Handicap;
        match.Player2HandicapRacks = player2Handicap;
        match.Player1Score = player1Handicap + match.Player1ActualRacks;
        match.Player2Score = player2Handicap + match.Player2ActualRacks;
        match.HandicapSnapshotApplied = true;
    }
}

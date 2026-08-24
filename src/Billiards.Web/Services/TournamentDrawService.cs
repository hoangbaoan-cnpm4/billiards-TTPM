using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Billiards.Web.Services
{
    public class TournamentDrawService : ITournamentDrawService
    {
        private readonly AppDbContext _context;
        private readonly IMatchRulesSnapshotService _matchRulesSnapshotService;
        private readonly IStandingsService _standingsService;

        public TournamentDrawService(
            AppDbContext context,
            IMatchRulesSnapshotService matchRulesSnapshotService,
            IStandingsService standingsService)
        {
            _context = context;
            _matchRulesSnapshotService = matchRulesSnapshotService;
            _standingsService = standingsService;
        }

        public async Task<List<TournamentGroup>> GenerateGroupsAsync(int stageId, int numberOfGroups, List<TournamentEntrant> entrants)
        {
            var stage = await _context.TournamentStages.FindAsync(stageId);
            if (stage == null) return new List<TournamentGroup>();
            if (stage.Type is not StageType.RoundRobin and not StageType.GroupToSingleElimination)
                throw new InvalidOperationException("Vòng đấu không phải thể thức vòng bảng.");
            if (numberOfGroups <= 0)
                throw new InvalidOperationException("Số bảng phải lớn hơn 0.");
            if (entrants.Count < numberOfGroups * 2)
                throw new InvalidOperationException("Mỗi bảng phải có ít nhất 2 đấu thủ.");
            if (entrants.Select(entrant => entrant.Id).Distinct().Count() != entrants.Count)
                throw new InvalidOperationException("Danh sách đấu thủ có phần tử bị trùng.");
            await EnsureEntrantsBelongToTournamentAsync(stage.TournamentId, entrants);

            var existingGroups = await _context.TournamentGroups
                .Include(group => group.Members)
                .Where(group => group.StageId == stageId)
                .OrderBy(group => group.Name)
                .ToListAsync();
            if (existingGroups.Count > 0)
            {
                return existingGroups;
            }

            // Sort by Tier asc, then RatingSnapshot desc
            var sortedEntrants = entrants.OrderBy(e => e.FinalTier).ThenByDescending(e => e.RatingSnapshot).ToList();

            var groups = new List<TournamentGroup>();
            for (int i = 0; i < numberOfGroups; i++)
            {
                groups.Add(new TournamentGroup
                {
                    StageId = stageId,
                    Name = $"Bảng {(char)('A' + i)}"
                });
            }

            // Snake draft distribution
            bool forward = true;
            int groupIndex = 0;

            foreach (var entrant in sortedEntrants)
            {
                groups[groupIndex].Members.Add(new GroupMember
                {
                    EntrantId = entrant.Id,
                    Points = 0,
                    GamesWon = 0,
                    GamesLost = 0
                });

                if (forward)
                {
                    groupIndex++;
                    if (groupIndex >= numberOfGroups)
                    {
                        groupIndex = numberOfGroups - 1;
                        forward = false;
                    }
                }
                else
                {
                    groupIndex--;
                    if (groupIndex < 0)
                    {
                        groupIndex = 0;
                        forward = true;
                    }
                }
            }

            _context.TournamentGroups.AddRange(groups);
            await _context.SaveChangesAsync();

            return groups;
        }

        public async Task<List<Match>> GenerateRoundRobinMatchesAsync(int stageId)
        {
            var stage = await _context.TournamentStages.FindAsync(stageId);
            if (stage == null) return new List<Match>();
            if (stage.Type is not StageType.RoundRobin and not StageType.GroupToSingleElimination)
                throw new InvalidOperationException("Vòng đấu không phải thể thức vòng tròn.");

            var existingMatches = await _context.Matches
                .Where(match => match.StageId == stageId)
                .OrderBy(match => match.Id)
                .ToListAsync();
            if (existingMatches.Count > 0)
            {
                return existingMatches;
            }

            var groups = await _context.TournamentGroups
                .Include(g => g.Members).ThenInclude(member => member.Entrant)
                .Where(g => g.StageId == stageId)
                .ToListAsync();

            if (groups.Count == 0)
                throw new InvalidOperationException("Chưa có bảng đấu để sinh lịch vòng tròn.");
            if (groups.Any(group => group.Members.Count < 2))
                throw new InvalidOperationException("Mỗi bảng phải có ít nhất 2 đấu thủ.");
            var memberIds = groups.SelectMany(group => group.Members).Select(member => member.EntrantId).ToList();
            if (memberIds.Distinct().Count() != memberIds.Count)
                throw new InvalidOperationException("Một đấu thủ không thể xuất hiện trong nhiều bảng của cùng vòng đấu.");

            var matches = new List<Match>();

            foreach (var group in groups)
            {
                int cycleCount = stage.CycleCount > 0 ? stage.CycleCount : 1;
                var dummy = new GroupMember { Id = -1 };

                for (int cycle = 1; cycle <= cycleCount; cycle++)
                {
                    // Copy members so we can rotate for each cycle
                    var cycleMembers = new List<GroupMember>(group.Members);
                    if (cycleMembers.Count % 2 != 0)
                    {
                        cycleMembers.Add(dummy);
                    }

                    int numRounds = cycleMembers.Count - 1;
                    for (int r = 0; r < numRounds; r++)
                    {
                        for (int i = 0; i < cycleMembers.Count / 2; i++)
                        {
                            var m1 = cycleMembers[i];
                            var m2 = cycleMembers[cycleMembers.Count - 1 - i];

                            if (m1.Id != -1 && m2.Id != -1)
                            {
                                var p1Id = cycle % 2 != 0 ? m1.EntrantId : m2.EntrantId;
                                var p2Id = cycle % 2 != 0 ? m2.EntrantId : m1.EntrantId;

                                matches.Add(new Match
                                {
                                    TournamentId = stage.TournamentId,
                                    StageId = stage.Id,
                                    GroupId = group.Id,
                                    Player1Id = p1Id,
                                    Player2Id = p2Id,
                                    Status = MatchStatus.Scheduled,
                                    BracketNode = $"C{cycle}-R{r + 1}"
                                });
                            }
                        }

                        var last = cycleMembers.Last();
                        cycleMembers.RemoveAt(cycleMembers.Count - 1);
                        cycleMembers.Insert(1, last);
                    }
                }
            }

            await _matchRulesSnapshotService.ApplyAsync(matches, stage);
            _context.Matches.AddRange(matches);
            await _context.SaveChangesAsync();

            return matches;
        }

        public async Task<List<Match>> GenerateLeagueMatchesAsync(int stageId, List<TournamentEntrant> participants)
        {
            var stage = await _context.TournamentStages.FindAsync(stageId);
            if (stage == null || participants.Count < 2) return new List<Match>();
            if (stage.Type != StageType.League)
                throw new InvalidOperationException("Vòng đấu không phải thể thức league.");
            if (participants.Select(participant => participant.Id).Distinct().Count() != participants.Count)
                throw new InvalidOperationException("Danh sách đấu thủ có phần tử bị trùng.");
            await EnsureEntrantsBelongToTournamentAsync(stage.TournamentId, participants);

            var existingMatches = await _context.Matches
                .Where(match => match.StageId == stageId)
                .OrderBy(match => match.Id)
                .ToListAsync();
            if (existingMatches.Count > 0)
            {
                return existingMatches;
            }

            var matches = new List<Match>();
            var members = participants.Select(p => new { Id = p.Id }).ToList();

            var dummy = new { Id = -1 };
            if (members.Count % 2 != 0)
            {
                members.Add(dummy);
            }

            int numRounds = members.Count - 1;
            for (int r = 0; r < numRounds; r++)
            {
                for (int i = 0; i < members.Count / 2; i++)
                {
                    var m1 = members[i];
                    var m2 = members[members.Count - 1 - i];

                    if (m1.Id != -1 && m2.Id != -1)
                    {
                        matches.Add(new Match
                        {
                            TournamentId = stage.TournamentId,
                            StageId = stage.Id,
                            Player1Id = m1.Id,
                            Player2Id = m2.Id,
                            Status = MatchStatus.Scheduled,
                            BracketNode = $"GW{r + 1}" // Gameweek
                        });
                    }
                }

                var last = members.Last();
                members.RemoveAt(members.Count - 1);
                members.Insert(1, last);
            }

            await _matchRulesSnapshotService.ApplyAsync(matches, stage);
            _context.Matches.AddRange(matches);
            await _context.SaveChangesAsync();
            return matches;
        }

        public async Task<List<Match>> GenerateSwissPairingsAsync(int stageId)
        {
            var stage = await _context.TournamentStages.FindAsync(stageId);
            if (stage == null) return new List<Match>();
            if (stage.Type != StageType.SwissSystem)
                throw new InvalidOperationException("Vòng đấu không phải thể thức Swiss.");

            var entrants = await _context.TournamentEntrants
                .Where(entrant => entrant.TournamentId == stage.TournamentId)
                .ToListAsync();
            if (entrants.Count < 2)
                throw new InvalidOperationException("Vòng Swiss cần ít nhất 2 đấu thủ.");

            var matches = await _context.Matches
                .Where(match => match.StageId == stageId)
                .OrderBy(match => match.Id)
                .ToListAsync();
            if (matches.Any(match => ParseSwissRound(match.BracketNode) is null))
                throw new InvalidOperationException("Vòng Swiss đang chứa trận không có mã vòng hợp lệ.");

            var lastRoundNumber = matches
                .Select(match => ParseSwissRound(match.BracketNode) ?? 0)
                .DefaultIfEmpty(0)
                .Max();
            if (lastRoundNumber > 0)
            {
                var lastRound = matches
                    .Where(match => ParseSwissRound(match.BracketNode) == lastRoundNumber)
                    .ToList();
                if (lastRound.Any(match => !IsFinalResult(match)))
                    throw new InvalidOperationException("Phải hoàn tất toàn bộ trận của vòng Swiss hiện tại trước khi ghép vòng mới.");
            }

            var standings = _standingsService.Calculate(stage, entrants, matches).ToList();
            var roundNum = lastRoundNumber + 1;
            var previousOpponents = entrants.ToDictionary(entrant => entrant.Id, _ => new HashSet<int>());
            foreach (var match in matches.Where(match => match.Player1Id.HasValue && match.Player2Id.HasValue))
            {
                previousOpponents[match.Player1Id!.Value].Add(match.Player2Id!.Value);
                previousOpponents[match.Player2Id!.Value].Add(match.Player1Id!.Value);
            }

            var newMatches = new List<Match>();
            var available = standings.Select(standing => standing.Entrant.Id).ToList();
            if (available.Count % 2 != 0)
            {
                var previousByeEntrants = matches
                    .Where(match => match.Status == MatchStatus.Walkover &&
                                    match.Player1Id.HasValue && !match.Player2Id.HasValue)
                    .Select(match => match.Player1Id!.Value)
                    .ToHashSet();
                var byeEntrantId = available
                    .AsEnumerable()
                    .Reverse()
                    .FirstOrDefault(entrantId => !previousByeEntrants.Contains(entrantId));
                if (byeEntrantId == 0)
                {
                    byeEntrantId = available[^1];
                }

                available.Remove(byeEntrantId);
                newMatches.Add(new Match
                {
                    TournamentId = stage.TournamentId,
                    StageId = stage.Id,
                    Player1Id = byeEntrantId,
                    WinnerId = byeEntrantId,
                    Status = MatchStatus.Walkover,
                    BracketNode = $"SW-R{roundNum}-M1"
                });
            }

            while (available.Count > 0)
            {
                var player1Id = available[0];
                available.RemoveAt(0);
                var opponentIndex = available.FindIndex(opponentId =>
                    !previousOpponents[player1Id].Contains(opponentId));
                if (opponentIndex < 0)
                {
                    opponentIndex = 0;
                }

                var player2Id = available[opponentIndex];
                available.RemoveAt(opponentIndex);
                newMatches.Add(new Match
                {
                    TournamentId = stage.TournamentId,
                    StageId = stage.Id,
                    Player1Id = player1Id,
                    Player2Id = player2Id,
                    Status = MatchStatus.Scheduled,
                    BracketNode = $"SW-R{roundNum}-M{newMatches.Count + 1}"
                });
            }

            await _matchRulesSnapshotService.ApplyAsync(newMatches, stage);
            _context.Matches.AddRange(newMatches);
            await _context.SaveChangesAsync();
            return newMatches;
        }

        public async Task<List<Match>> GenerateKnockoutBracketAsync(TournamentStage stage, List<TournamentEntrant> participants)
        {
            if (stage.Type is not StageType.SingleElimination and not StageType.DoubleElimination)
                throw new InvalidOperationException("Vòng đấu không phải thể thức loại trực tiếp.");
            if (participants.Count < 2)
                throw new InvalidOperationException("Vòng loại trực tiếp cần ít nhất 2 đấu thủ.");
            if (participants.Select(participant => participant.Id).Distinct().Count() != participants.Count)
                throw new InvalidOperationException("Danh sách đấu thủ có phần tử bị trùng.");

            if (stage.Id > 0)
            {
                var persistedStage = await _context.TournamentStages
                    .AsNoTracking()
                    .SingleOrDefaultAsync(item => item.Id == stage.Id);
                if (persistedStage is null || persistedStage.TournamentId != stage.TournamentId)
                {
                    throw new InvalidOperationException("Vòng đấu không thuộc giải được cung cấp.");
                }
                await EnsureEntrantsBelongToTournamentAsync(stage.TournamentId, participants);
            }

            if (stage.Type == StageType.DoubleElimination)
            {
                var doubleEliminationMatches = GenerateDoubleEliminationBracket(stage, participants);
                await _matchRulesSnapshotService.ApplyAsync(doubleEliminationMatches, stage);
                return doubleEliminationMatches;
            }

            var matches = new List<Match>();

            int bracketSize = 1;
            while (bracketSize < participants.Count) bracketSize *= 2;
            int matchCount = bracketSize / 2;
            
            var rounds = new List<List<Match>>();
            var r1 = new List<Match>();

            for (int i = 0; i < matchCount; i++)
            {
                var p1 = i < participants.Count ? participants[i] : null;
                var p2 = (bracketSize - 1 - i) < participants.Count ? participants[bracketSize - 1 - i] : null;

                var match = new Match
                {
                    TournamentId = stage.TournamentId,
                    StageId = stage.Id,
                    Player1Id = p1?.Id,
                    Player2Id = p2?.Id,
                    Status = p1 == null || p2 == null ? MatchStatus.Walkover : MatchStatus.Scheduled,
                    WinnerId = p1 == null ? p2?.Id : (p2 == null ? p1?.Id : null),
                    BracketNode = $"R1-M{i + 1}"
                };
                r1.Add(match);
                matches.Add(match);
            }
            rounds.Add(r1);

            int currentRoundMatchCount = matchCount;
            int round = 2;
            var prevRound = r1;
            
            while (currentRoundMatchCount > 1)
            {
                int nextRoundMatchCount = currentRoundMatchCount / 2;
                var nextRound = new List<Match>();
                for (int i = 0; i < nextRoundMatchCount; i++)
                {
                    var match = new Match
                    {
                        TournamentId = stage.TournamentId,
                        StageId = stage.Id,
                        Status = MatchStatus.Scheduled,
                        BracketNode = $"R{round}-M{i + 1}"
                    };
                    nextRound.Add(match);
                    matches.Add(match);

                    // Graph Links
                    prevRound[i * 2].NextMatch = match;
                    prevRound[i * 2].IsNextMatchPlayer1 = true;
                    prevRound[i * 2 + 1].NextMatch = match;
                    prevRound[i * 2 + 1].IsNextMatchPlayer1 = false;
                }
                prevRound = nextRound;
                currentRoundMatchCount = nextRoundMatchCount;
                round++;
            }

            PropagateResolvedByes(matches);

            if (stage.HasThirdPlaceMatch && matches.Count >= 3)
            {
                // Find the semi-final matches (the 2 matches that lead to the final)
                // The final is the very last match in `matches` before this block
                var finalMatch = matches.LastOrDefault(m => m.BracketNode != null && m.BracketNode.StartsWith($"R{round - 1}"));
                
                if (prevRound.Count == 1) // prevRound is the final
                {
                    // The semi-finals are the ones pointing to prevRound[0]
                    var semis = matches.Where(m => m.NextMatch == prevRound[0]).ToList();
                    if (semis.Count == 2)
                    {
                        var thirdPlaceMatch = new Match
                        {
                            TournamentId = stage.TournamentId,
                            StageId = stage.Id,
                            Status = MatchStatus.Scheduled,
                            BracketNode = "3RD"
                        };
                        matches.Add(thirdPlaceMatch);

                        semis[0].NextLoserMatch = thirdPlaceMatch;
                        semis[0].IsNextLoserMatchPlayer1 = true;

                        semis[1].NextLoserMatch = thirdPlaceMatch;
                        semis[1].IsNextLoserMatchPlayer1 = false;
                    }
                }
            }

            await _matchRulesSnapshotService.ApplyAsync(matches, stage);
            return matches;
        }

        private List<Match> GenerateDoubleEliminationBracket(TournamentStage stage, List<TournamentEntrant> participants)
        {
            var matches = new List<Match>();
            if (participants.Count < 2) return matches;

            if (participants.Count == 2)
            {
                var winnersMatch = new Match
                {
                    TournamentId = stage.TournamentId,
                    StageId = stage.Id,
                    Player1Id = participants[0].Id,
                    Player2Id = participants[1].Id,
                    Status = MatchStatus.Scheduled,
                    BracketNode = "W-R1-M1"
                };
                var twoPlayerGrandFinal1 = new Match
                {
                    TournamentId = stage.TournamentId,
                    StageId = stage.Id,
                    Status = MatchStatus.Scheduled,
                    BracketNode = "GF-1"
                };
                var twoPlayerGrandFinal2 = new Match
                {
                    TournamentId = stage.TournamentId,
                    StageId = stage.Id,
                    Status = MatchStatus.Scheduled,
                    BracketNode = "GF-2"
                };

                winnersMatch.NextMatch = twoPlayerGrandFinal1;
                winnersMatch.IsNextMatchPlayer1 = true;
                winnersMatch.NextLoserMatch = twoPlayerGrandFinal1;
                winnersMatch.IsNextLoserMatchPlayer1 = false;
                twoPlayerGrandFinal1.NextMatch = twoPlayerGrandFinal2;
                twoPlayerGrandFinal1.IsNextMatchPlayer1 = true;
                twoPlayerGrandFinal1.NextLoserMatch = twoPlayerGrandFinal2;
                twoPlayerGrandFinal1.IsNextLoserMatchPlayer1 = false;

                return new List<Match> { winnersMatch, twoPlayerGrandFinal1, twoPlayerGrandFinal2 };
            }

            int bracketSize = 1;
            while (bracketSize < participants.Count) bracketSize *= 2;
            int wbMatchCount = bracketSize / 2;
            
            var wbRounds = new List<List<Match>>();
            var wR1 = new List<Match>();
            for (int i = 0; i < wbMatchCount; i++)
            {
                var p1 = i < participants.Count ? participants[i] : null;
                var p2 = (bracketSize - 1 - i) < participants.Count ? participants[bracketSize - 1 - i] : null;
                var match = new Match
                {
                    TournamentId = stage.TournamentId,
                    StageId = stage.Id,
                    Player1Id = p1?.Id,
                    Player2Id = p2?.Id,
                    Status = p1 == null || p2 == null ? MatchStatus.Walkover : MatchStatus.Scheduled,
                    WinnerId = p1 == null ? p2?.Id : (p2 == null ? p1?.Id : null),
                    BracketNode = $"W-R1-M{i + 1}"
                };
                wR1.Add(match);
                matches.Add(match);
            }
            wbRounds.Add(wR1);

            int currentWBMatchCount = wbMatchCount;
            int wbRoundNum = 2;
            var prevWbRound = wR1;

            while (currentWBMatchCount > 1)
            {
                int nextCount = currentWBMatchCount / 2;
                var nextWbRound = new List<Match>();
                for (int i = 0; i < nextCount; i++)
                {
                    var match = new Match
                    {
                        TournamentId = stage.TournamentId,
                        StageId = stage.Id,
                        Status = MatchStatus.Scheduled,
                        BracketNode = $"W-R{wbRoundNum}-M{i + 1}"
                    };
                    nextWbRound.Add(match);
                    matches.Add(match);

                    prevWbRound[i * 2].NextMatch = match;
                    prevWbRound[i * 2].IsNextMatchPlayer1 = true;
                    prevWbRound[i * 2 + 1].NextMatch = match;
                    prevWbRound[i * 2 + 1].IsNextMatchPlayer1 = false;
                }
                wbRounds.Add(nextWbRound);
                prevWbRound = nextWbRound;
                currentWBMatchCount = nextCount;
                wbRoundNum++;
            }

            var lbRounds = new List<List<Match>>();
            var prevLbRound = new List<Match>();
            int lbRoundNum = 1;
            
            for (int w = 0; w < wbRounds.Count - 1; w++)
            {
                var wRound = wbRounds[w];
                if (w == 0)
                {
                    var lRound = new List<Match>();
                    int count = wRound.Count / 2;
                    for (int i = 0; i < count; i++)
                    {
                        var match = new Match
                        {
                            TournamentId = stage.TournamentId,
                            StageId = stage.Id,
                            Status = MatchStatus.Scheduled,
                            BracketNode = $"L-R{lbRoundNum}-M{i + 1}"
                        };
                        lRound.Add(match);
                        matches.Add(match);

                        wRound[i * 2].NextLoserMatch = match;
                        wRound[i * 2].IsNextLoserMatchPlayer1 = true;
                        wRound[i * 2 + 1].NextLoserMatch = match;
                        wRound[i * 2 + 1].IsNextLoserMatchPlayer1 = false;
                    }
                    lbRounds.Add(lRound);
                    prevLbRound = lRound;
                    lbRoundNum++;
                }
                else
                {
                    var lRoundMajor = new List<Match>();
                    for (int i = 0; i < prevLbRound.Count; i++)
                    {
                        var match = new Match
                        {
                            TournamentId = stage.TournamentId,
                            StageId = stage.Id,
                            Status = MatchStatus.Scheduled,
                            BracketNode = $"L-R{lbRoundNum}-M{i + 1}"
                        };
                        lRoundMajor.Add(match);
                        matches.Add(match);

                        prevLbRound[i].NextMatch = match;
                        prevLbRound[i].IsNextMatchPlayer1 = true;

                        int wLoserIdx = wRound.Count - 1 - i;
                        wRound[wLoserIdx].NextLoserMatch = match;
                        wRound[wLoserIdx].IsNextLoserMatchPlayer1 = false;
                    }
                    lbRounds.Add(lRoundMajor);
                    prevLbRound = lRoundMajor;
                    lbRoundNum++;

                    if (prevLbRound.Count > 1)
                    {
                        var lRoundMinor = new List<Match>();
                        int minorCount = prevLbRound.Count / 2;
                        for (int i = 0; i < minorCount; i++)
                        {
                            var match = new Match
                            {
                                TournamentId = stage.TournamentId,
                                StageId = stage.Id,
                                Status = MatchStatus.Scheduled,
                                BracketNode = $"L-R{lbRoundNum}-M{i + 1}"
                            };
                            lRoundMinor.Add(match);
                            matches.Add(match);

                            prevLbRound[i * 2].NextMatch = match;
                            prevLbRound[i * 2].IsNextMatchPlayer1 = true;
                            prevLbRound[i * 2 + 1].NextMatch = match;
                            prevLbRound[i * 2 + 1].IsNextMatchPlayer1 = false;
                        }
                        lbRounds.Add(lRoundMinor);
                        prevLbRound = lRoundMinor;
                        lbRoundNum++;
                    }
                }
            }

            var lbFinal = new Match
            {
                TournamentId = stage.TournamentId,
                StageId = stage.Id,
                Status = MatchStatus.Scheduled,
                BracketNode = $"L-R{lbRoundNum}-M1"
            };
            matches.Add(lbFinal);

            prevLbRound.First().NextMatch = lbFinal;
            prevLbRound.First().IsNextMatchPlayer1 = true;

            wbRounds.Last().First().NextLoserMatch = lbFinal;
            wbRounds.Last().First().IsNextLoserMatchPlayer1 = false;

            var grandFinal1 = new Match
            {
                TournamentId = stage.TournamentId,
                StageId = stage.Id,
                Status = MatchStatus.Scheduled,
                BracketNode = "GF-1"
            };
            matches.Add(grandFinal1);

            wbRounds.Last().First().NextMatch = grandFinal1;
            wbRounds.Last().First().IsNextMatchPlayer1 = true;

            lbFinal.NextMatch = grandFinal1;
            lbFinal.IsNextMatchPlayer1 = false;

            var grandFinal2 = new Match
            {
                TournamentId = stage.TournamentId,
                StageId = stage.Id,
                Status = MatchStatus.Scheduled,
                BracketNode = "GF-2"
            };
            matches.Add(grandFinal2);

            grandFinal1.NextLoserMatch = grandFinal2; // WB Winner loses GF-1 => P2 in GF-2
            grandFinal1.IsNextLoserMatchPlayer1 = false;

            grandFinal1.NextMatch = grandFinal2; // LB Winner wins GF-1 => P1 in GF-2
            grandFinal1.IsNextMatchPlayer1 = true;

            PropagateResolvedByes(matches);

            return matches;
        }

        public async Task<List<Match>> GenerateGroupToBracketAsync(int groupStageId, int knockoutStageId, int advancePerGroup, string? advanceFormat = null)
        {
            var groupStage = await _context.TournamentStages.FindAsync(groupStageId);
            var knockoutStage = await _context.TournamentStages.FindAsync(knockoutStageId);
            
            if (groupStage == null || knockoutStage == null) return new List<Match>();
            if (groupStage.TournamentId != knockoutStage.TournamentId)
            {
                throw new InvalidOperationException("Hai vòng đấu không thuộc cùng một giải.");
            }

            if (groupStage.Type is not StageType.RoundRobin and not StageType.GroupToSingleElimination)
                throw new InvalidOperationException("Vòng nguồn không phải vòng bảng.");
            if (knockoutStage.Type is not StageType.SingleElimination and not StageType.DoubleElimination)
                throw new InvalidOperationException("Vòng đích không phải vòng loại trực tiếp.");
            if (advancePerGroup <= 0)
                throw new InvalidOperationException("Số đấu thủ đi tiếp mỗi bảng phải lớn hơn 0.");

            var existingKnockoutMatches = await _context.Matches
                .Where(match => match.StageId == knockoutStageId)
                .OrderBy(match => match.Id)
                .ToListAsync();
            if (existingKnockoutMatches.Count > 0)
            {
                return existingKnockoutMatches;
            }

            var groups = await _context.TournamentGroups
                .Include(g => g.Members).ThenInclude(member => member.Entrant)
                .Where(g => g.StageId == groupStageId)
                .OrderBy(g => g.Name)
                .ToListAsync();

            var matches = await _context.Matches
                .Where(m => m.StageId == groupStageId &&
                            (m.Status == MatchStatus.Confirmed ||
                             m.Status == MatchStatus.Completed ||
                             m.Status == MatchStatus.Walkover))
                .ToListAsync();
            var allGroupMatches = await _context.Matches
                .Where(match => match.StageId == groupStageId)
                .ToListAsync();
            if (allGroupMatches.Count == 0 || allGroupMatches.Any(match => !IsFinalResult(match)))
                throw new InvalidOperationException("Phải hoàn tất toàn bộ trận vòng bảng trước khi tạo bracket.");

            var standings = new Dictionary<int, IReadOnlyList<StandingEntry>>();
            var allRankings = new List<(StandingEntry Standing, int GroupIndex, int RankInGroup)>();

            for (int i = 0; i < groups.Count; i++)
            {
                var group = groups[i];
                var groupMatches = matches.Where(m => m.GroupId == group.Id).ToList();
                var sorted = _standingsService.Calculate(
                    groupStage,
                    group.Members.Select(member => member.Entrant),
                    groupMatches);
                
                standings[group.Id] = sorted;
                
                for (int rank = 0; rank < sorted.Count; rank++)
                {
                    allRankings.Add((sorted[rank], i, rank + 1));
                }
            }

            var advancingEntrants = new List<TournamentEntrant>();
            
            static Task<TournamentEntrant> GetEntrant(StandingEntry? standing) =>
                standing is null
                    ? throw new InvalidOperationException("Không đủ đấu thủ đạt thứ hạng theo mẫu đi tiếp đã chọn.")
                    : Task.FromResult(standing.Entrant);

            List<StandingEntry> GetBestFromCrossGroup(int rankInGroup, int count)
            {
                return allRankings.Where(x => x.RankInGroup == rankInGroup)
                    .OrderByDescending(x => x.Standing.Points)
                    .ThenByDescending(x => x.Standing.Difference)
                    .ThenByDescending(x => x.Standing.GamesWon)
                    .ThenBy(x => x.GroupIndex)
                    .Take(count)
                    .Select(x => x.Standing)
                    .ToList();
            }

            bool usedTemplate = false;

            if (!string.IsNullOrEmpty(advanceFormat))
            {
                if (groups.Count == 3)
                {
                    var best2nds = GetBestFromCrossGroup(2, 3);
                    var best3rds = GetBestFromCrossGroup(3, 3);

                    if (advanceFormat == "3G-4")
                    {
                        // Semi 1: 1A vs Best 2nd
                        // Semi 2: 1B vs 1C
                        advancingEntrants.Add(await GetEntrant(standings[groups[0].Id].ElementAtOrDefault(0))); // 1A (0)
                        advancingEntrants.Add(await GetEntrant(standings[groups[1].Id].ElementAtOrDefault(0))); // 1B (1)
                        advancingEntrants.Add(await GetEntrant(standings[groups[2].Id].ElementAtOrDefault(0))); // 1C (2)
                        advancingEntrants.Add(await GetEntrant(best2nds.ElementAtOrDefault(0))); // Best 2nd (3)
                        usedTemplate = true;
                    }
                    else if (advanceFormat == "3G-8")
                    {
                        // QF1: 1A vs Best 3rd 1 (0, 7)
                        // QF2: 2B vs 2C (1, 6)
                        // QF3: 1B vs Best 3rd 2 (2, 5)
                        // QF4: 1C vs 2A (3, 4)
                        advancingEntrants.Add(await GetEntrant(standings[groups[0].Id].ElementAtOrDefault(0))); // 1A (0)
                        advancingEntrants.Add(await GetEntrant(standings[groups[1].Id].ElementAtOrDefault(1))); // 2B (1)
                        advancingEntrants.Add(await GetEntrant(standings[groups[1].Id].ElementAtOrDefault(0))); // 1B (2)
                        advancingEntrants.Add(await GetEntrant(standings[groups[2].Id].ElementAtOrDefault(0))); // 1C (3)
                        
                        advancingEntrants.Add(await GetEntrant(standings[groups[0].Id].ElementAtOrDefault(1))); // 2A (4)
                        advancingEntrants.Add(await GetEntrant(best3rds.ElementAtOrDefault(1))); // Best 3rd 2 (5)
                        advancingEntrants.Add(await GetEntrant(standings[groups[2].Id].ElementAtOrDefault(1))); // 2C (6)
                        advancingEntrants.Add(await GetEntrant(best3rds.ElementAtOrDefault(0))); // Best 3rd 1 (7)
                        usedTemplate = true;
                    }
                }
                else if (groups.Count == 2)
                {
                    if (advanceFormat == "2G-4")
                    {
                        // Semi 1: 1A vs 2B (0, 3)
                        // Semi 2: 1B vs 2A (1, 2)
                        advancingEntrants.Add(await GetEntrant(standings[groups[0].Id].ElementAtOrDefault(0))); // 1A (0)
                        advancingEntrants.Add(await GetEntrant(standings[groups[1].Id].ElementAtOrDefault(0))); // 1B (1)
                        advancingEntrants.Add(await GetEntrant(standings[groups[0].Id].ElementAtOrDefault(1))); // 2A (2)
                        advancingEntrants.Add(await GetEntrant(standings[groups[1].Id].ElementAtOrDefault(1))); // 2B (3)
                        usedTemplate = true;
                    }
                    else if (advanceFormat == "2G-8")
                    {
                        // QF1: 1A vs 4B (0, 7)
                        // QF2: 2B vs 3A (1, 6)
                        // QF3: 1B vs 4A (2, 5)
                        // QF4: 2A vs 3B (3, 4)
                        advancingEntrants.Add(await GetEntrant(standings[groups[0].Id].ElementAtOrDefault(0))); // 1A (0)
                        advancingEntrants.Add(await GetEntrant(standings[groups[1].Id].ElementAtOrDefault(1))); // 2B (1)
                        advancingEntrants.Add(await GetEntrant(standings[groups[1].Id].ElementAtOrDefault(0))); // 1B (2)
                        advancingEntrants.Add(await GetEntrant(standings[groups[0].Id].ElementAtOrDefault(1))); // 2A (3)

                        advancingEntrants.Add(await GetEntrant(standings[groups[1].Id].ElementAtOrDefault(2))); // 3B (4)
                        advancingEntrants.Add(await GetEntrant(standings[groups[0].Id].ElementAtOrDefault(3))); // 4A (5)
                        advancingEntrants.Add(await GetEntrant(standings[groups[0].Id].ElementAtOrDefault(2))); // 3A (6)
                        advancingEntrants.Add(await GetEntrant(standings[groups[1].Id].ElementAtOrDefault(3))); // 4B (7)
                        usedTemplate = true;
                    }
                }
                else if (groups.Count == 4)
                {
                    if (advanceFormat == "4G-4")
                    {
                        // Semi 1: 1A vs 1C (0, 3)
                        // Semi 2: 1B vs 1D (1, 2)
                        advancingEntrants.Add(await GetEntrant(standings[groups[0].Id].ElementAtOrDefault(0))); // 1A (0)
                        advancingEntrants.Add(await GetEntrant(standings[groups[1].Id].ElementAtOrDefault(0))); // 1B (1)
                        advancingEntrants.Add(await GetEntrant(standings[groups[3].Id].ElementAtOrDefault(0))); // 1D (2)
                        advancingEntrants.Add(await GetEntrant(standings[groups[2].Id].ElementAtOrDefault(0))); // 1C (3)
                        usedTemplate = true;
                    }
                    else if (advanceFormat == "4G-8")
                    {
                        // QF1: 1A vs 2B (0, 7)
                        // QF2: 1C vs 2D (1, 6)
                        // QF3: 1B vs 2A (2, 5)
                        // QF4: 1D vs 2C (3, 4)
                        advancingEntrants.Add(await GetEntrant(standings[groups[0].Id].ElementAtOrDefault(0))); // 1A (0)
                        advancingEntrants.Add(await GetEntrant(standings[groups[2].Id].ElementAtOrDefault(0))); // 1C (1)
                        advancingEntrants.Add(await GetEntrant(standings[groups[1].Id].ElementAtOrDefault(0))); // 1B (2)
                        advancingEntrants.Add(await GetEntrant(standings[groups[3].Id].ElementAtOrDefault(0))); // 1D (3)

                        advancingEntrants.Add(await GetEntrant(standings[groups[2].Id].ElementAtOrDefault(1))); // 2C (4)
                        advancingEntrants.Add(await GetEntrant(standings[groups[0].Id].ElementAtOrDefault(1))); // 2A (5)
                        advancingEntrants.Add(await GetEntrant(standings[groups[3].Id].ElementAtOrDefault(1))); // 2D (6)
                        advancingEntrants.Add(await GetEntrant(standings[groups[1].Id].ElementAtOrDefault(1))); // 2B (7)
                        usedTemplate = true;
                    }
                }
            }

            if (!usedTemplate)
            {
                // Fallback for N groups: just interleave 1sts, 2nds, 3rds
                for (int rank = 0; rank < advancePerGroup; rank++)
                {
                    foreach (var group in groups)
                    {
                        var top = standings[group.Id];
                        if (rank < top.Count)
                        {
                            var e = await GetEntrant(top[rank]);
                            if (e != null) advancingEntrants.Add(e);
                        }
                    }
                }
            }
            
            if (advancingEntrants.Count < 2)
                throw new InvalidOperationException("Cần ít nhất 2 đấu thủ đi tiếp để tạo bracket.");
            if (advancingEntrants.Select(entrant => entrant.Id).Distinct().Count() != advancingEntrants.Count)
                throw new InvalidOperationException("Danh sách đấu thủ đi tiếp bị trùng.");

            // The knockout generator pairs the first seed with the last, the second with
            // the second-to-last, and so on.  For the 3-group templates, arrange the
            // qualifiers into those slots after applying the no-immediate-rematch rule.
            // The existing 2- and 4-group templates already have explicit cross-group
            // pairings, so their established bracket layout is retained.
            var bracketEntrants = groups.Count == 3 && usedTemplate
                ? BuildThreeGroupBracketOrder(advancingEntrants, allRankings)
                : advancingEntrants;

            var generatedMatches = await GenerateKnockoutBracketAsync(knockoutStage, bracketEntrants);
            _context.Matches.AddRange(generatedMatches);
            await _context.SaveChangesAsync();
            return generatedMatches;
        }

        private static List<TournamentEntrant> BuildThreeGroupBracketOrder(
            IReadOnlyList<TournamentEntrant> entrants,
            IReadOnlyList<(StandingEntry Standing, int GroupIndex, int RankInGroup)> rankings)
        {
            var seeds = entrants.Select(entrant =>
            {
                var ranking = rankings.Single(item => item.Standing.Entrant.Id == entrant.Id);
                return new GroupBracketSeed(entrant, ranking.Standing, ranking.GroupIndex, ranking.RankInGroup);
            }).ToList();

            if (seeds.Count == 4)
            {
                // Three group winners and one best runner-up.  The runner-up meets the
                // lowest-ranked eligible group winner; this avoids a repeat of the group
                // stage without changing who qualified.
                var runnerUp = seeds.Single(seed => seed.RankInGroup == 2);
                var winners = seeds.Where(seed => seed.RankInGroup == 1).ToList();
                var opponent = winners
                    .Where(seed => seed.GroupIndex != runnerUp.GroupIndex)
                    .OrderBy(seed => seed, GroupBracketSeedWeakestFirstComparer.Instance)
                    .FirstOrDefault();

                if (opponent != null)
                {
                    var remainingWinners = winners.Where(seed => seed != opponent).ToList();
                    return ToBracketOrder([
                        (opponent, runnerUp),
                        (remainingWinners[0], remainingWinners[1])
                    ]);
                }
            }

            // For the eight-player 3-group template, use the highest available seed
            // against the lowest eligible seed. Backtracking ensures that all first-round
            // matches are cross-group whenever a complete cross-group draw exists.
            var crossGroupPairs = FindPairs(seeds, requireDifferentGroups: true);
            var pairs = crossGroupPairs ?? FindPairs(seeds, requireDifferentGroups: false);
            return pairs is null
                ? entrants.ToList()
                : ToBracketOrder(pairs);
        }

        private static List<(GroupBracketSeed Player1, GroupBracketSeed Player2)>? FindPairs(
            IReadOnlyList<GroupBracketSeed> seeds,
            bool requireDifferentGroups)
        {
            var ordered = seeds.OrderBy(seed => seed, GroupBracketSeedStrongestFirstComparer.Instance).ToList();
            return FindPairsCore(ordered, requireDifferentGroups);
        }

        private static List<(GroupBracketSeed Player1, GroupBracketSeed Player2)>? FindPairsCore(
            IReadOnlyList<GroupBracketSeed> remaining,
            bool requireDifferentGroups)
        {
            if (remaining.Count == 0)
            {
                return new List<(GroupBracketSeed Player1, GroupBracketSeed Player2)>();
            }

            var player1 = remaining[0];
            var candidates = remaining
                .Skip(1)
                .Where(candidate => !requireDifferentGroups || candidate.GroupIndex != player1.GroupIndex)
                .OrderBy(candidate => candidate, GroupBracketSeedWeakestFirstComparer.Instance);

            foreach (var player2 in candidates)
            {
                var next = remaining.Where(seed => seed != player1 && seed != player2).ToList();
                var followingPairs = FindPairsCore(next, requireDifferentGroups);
                if (followingPairs is null)
                {
                    continue;
                }

                followingPairs.Insert(0, (player1, player2));
                return followingPairs;
            }

            return null;
        }

        private static List<TournamentEntrant> ToBracketOrder(
            IReadOnlyList<(GroupBracketSeed Player1, GroupBracketSeed Player2)> pairs)
        {
            var slots = new TournamentEntrant[pairs.Count * 2];
            for (var matchIndex = 0; matchIndex < pairs.Count; matchIndex++)
            {
                slots[matchIndex] = pairs[matchIndex].Player1.Entrant;
                slots[slots.Length - 1 - matchIndex] = pairs[matchIndex].Player2.Entrant;
            }

            return slots.ToList();
        }

        private sealed record GroupBracketSeed(
            TournamentEntrant Entrant,
            StandingEntry Standing,
            int GroupIndex,
            int RankInGroup);

        private sealed class GroupBracketSeedStrongestFirstComparer : IComparer<GroupBracketSeed>
        {
            public static readonly GroupBracketSeedStrongestFirstComparer Instance = new();

            public int Compare(GroupBracketSeed? left, GroupBracketSeed? right)
            {
                if (ReferenceEquals(left, right)) return 0;
                if (left is null) return 1;
                if (right is null) return -1;

                var comparison = left.RankInGroup.CompareTo(right.RankInGroup);
                if (comparison != 0) return comparison;
                comparison = right.Standing.Points.CompareTo(left.Standing.Points);
                if (comparison != 0) return comparison;
                comparison = right.Standing.Difference.CompareTo(left.Standing.Difference);
                if (comparison != 0) return comparison;
                comparison = right.Standing.GamesWon.CompareTo(left.Standing.GamesWon);
                if (comparison != 0) return comparison;
                comparison = left.GroupIndex.CompareTo(right.GroupIndex);
                if (comparison != 0) return comparison;
                return left.Entrant.Id.CompareTo(right.Entrant.Id);
            }
        }

        private sealed class GroupBracketSeedWeakestFirstComparer : IComparer<GroupBracketSeed>
        {
            public static readonly GroupBracketSeedWeakestFirstComparer Instance = new();

            public int Compare(GroupBracketSeed? left, GroupBracketSeed? right) =>
                GroupBracketSeedStrongestFirstComparer.Instance.Compare(right, left);
        }

        public async Task<List<TournamentEntrant>> PairRandomDoublesAsync(int tournamentId)
        {
            var tournament = await _context.Tournaments.FindAsync(tournamentId);
            if (tournament == null) return new List<TournamentEntrant>();
            if (tournament.Format != TournamentFormat.Doubles)
            {
                throw new InvalidOperationException("Chỉ giải đấu thể thức đôi mới được phép ghép đôi.");
            }

            var singleEntrants = await _context.TournamentEntrants
                .Include(e => e.Members).ThenInclude(m => m.Athlete)
                .Where(e => e.TournamentId == tournamentId && e.Members.Count == 1)
                .ToListAsync();

            if (!singleEntrants.Any()) return new List<TournamentEntrant>();

            var singleEntrantIds = singleEntrants.Select(entrant => entrant.Id).ToList();
            var entrantsInUse = await _context.Matches.AnyAsync(match =>
                    match.TournamentId == tournamentId &&
                    ((match.Player1Id.HasValue && singleEntrantIds.Contains(match.Player1Id.Value)) ||
                     (match.Player2Id.HasValue && singleEntrantIds.Contains(match.Player2Id.Value)) ||
                     (match.WinnerId.HasValue && singleEntrantIds.Contains(match.WinnerId.Value)))) ||
                await _context.GroupMembers.AnyAsync(member => singleEntrantIds.Contains(member.EntrantId));
            if (entrantsInUse)
            {
                throw new InvalidOperationException("Không thể ghép đôi sau khi entrant đã được dùng trong bảng hoặc trận đấu.");
            }

            var sortedPool = singleEntrants
                .OrderBy(e => e.FinalTier ?? e.ProposedTier)
                .ThenByDescending(e => e.RatingSnapshot)
                .ToList();

            var pairedEntrants = new List<TournamentEntrant>();
            var entrantByAthleteId = new Dictionary<Guid, TournamentEntrant>();
            int i = 0;
            int j = sortedPool.Count - 1;

            while (i < j)
            {
                var p1 = sortedPool[i];
                var p2 = sortedPool[j];

                var newEntrant = new TournamentEntrant
                {
                    TournamentId = tournamentId,
                    TeamName = $"{p1.Members.First().Athlete?.DisplayName} / {p2.Members.First().Athlete?.DisplayName}",
                    RatingSnapshot = (p1.RatingSnapshot ?? 0) + (p2.RatingSnapshot ?? 0),
                    FinalTier = ((p1.FinalTier ?? p1.ProposedTier ?? 0) + (p2.FinalTier ?? p2.ProposedTier ?? 0)) / 2
                };

                newEntrant.Members.Add(new TournamentEntrantMember { AthleteId = p1.Members.First().AthleteId });
                newEntrant.Members.Add(new TournamentEntrantMember { AthleteId = p2.Members.First().AthleteId });

                pairedEntrants.Add(newEntrant);
                entrantByAthleteId[p1.Members.First().AthleteId] = newEntrant;
                entrantByAthleteId[p2.Members.First().AthleteId] = newEntrant;

                i++;
                j--;
            }

            if (i == j)
            {
                var p = sortedPool[i];
                var newEntrant = new TournamentEntrant
                {
                    TournamentId = tournamentId,
                    TeamName = $"{p.Members.First().Athlete?.DisplayName} (Solo)",
                    RatingSnapshot = p.RatingSnapshot,
                    FinalTier = p.FinalTier ?? p.ProposedTier
                };
                newEntrant.Members.Add(new TournamentEntrantMember { AthleteId = p.Members.First().AthleteId });
                pairedEntrants.Add(newEntrant);
                entrantByAthleteId[p.Members.First().AthleteId] = newEntrant;
            }

            await using var transaction = _context.Database.IsRelational()
                ? await _context.Database.BeginTransactionAsync()
                : null;
            try
            {
                var approvedRequests = await _context.RegistrationRequests
                    .Where(request => request.TournamentId == tournamentId &&
                                      request.Status == RegistrationRequestStatus.Approved &&
                                      request.AthleteId.HasValue &&
                                      request.EntrantId.HasValue &&
                                      singleEntrantIds.Contains(request.EntrantId.Value))
                    .ToListAsync();
                if (approvedRequests.Count != singleEntrants.Count)
                {
                    throw new InvalidOperationException("Danh sách entrant không khớp với các đăng ký đã duyệt.");
                }

                // Remove old membership rows first so the database-level unique athlete
                // guard remains valid throughout the pairing transaction.
                _context.TournamentEntrantMembers.RemoveRange(singleEntrants.SelectMany(entrant => entrant.Members));
                await _context.SaveChangesAsync();

                _context.TournamentEntrants.AddRange(pairedEntrants);
                await _context.SaveChangesAsync();

                foreach (var request in approvedRequests)
                {
                    if (!entrantByAthleteId.TryGetValue(request.AthleteId!.Value, out var pairedEntrant))
                    {
                        throw new InvalidOperationException("Không tìm thấy đội mới cho đăng ký đã duyệt.");
                    }
                    request.EntrantId = pairedEntrant.Id;
                    request.Entrant = pairedEntrant;
                }
                await _context.SaveChangesAsync();

                _context.TournamentEntrants.RemoveRange(singleEntrants);
                await _context.SaveChangesAsync();
                if (transaction is not null) await transaction.CommitAsync();
                return pairedEntrants;
            }
            catch
            {
                if (transaction is not null) await transaction.RollbackAsync();
                throw;
            }
        }

        private static void PropagateResolvedByes(IReadOnlyCollection<Match> matches)
        {
            var changed = true;
            while (changed)
            {
                changed = false;

                foreach (var source in matches.Where(IsResolvedBracketSource))
                {
                    var winnerId = source.Status == MatchStatus.Cancelled ? null : ResolveWinnerId(source);
                    var loserId = source.Status == MatchStatus.Cancelled || source.Status == MatchStatus.Walkover
                        ? null
                        : ResolveLoserId(source, winnerId);

                    if (source.NextMatch is not null && winnerId.HasValue)
                    {
                        changed |= AssignPlayer(source.NextMatch, source.IsNextMatchPlayer1, winnerId.Value);
                    }

                    if (source.NextLoserMatch is not null && loserId.HasValue)
                    {
                        changed |= AssignPlayer(source.NextLoserMatch, source.IsNextLoserMatchPlayer1, loserId.Value);
                    }
                }

                foreach (var target in matches.Where(match => match.Status == MatchStatus.Scheduled))
                {
                    var player1Resolved = IsTargetSlotResolved(matches, target, player1Slot: true);
                    var player2Resolved = IsTargetSlotResolved(matches, target, player1Slot: false);
                    if (!player1Resolved || !player2Resolved)
                    {
                        continue;
                    }

                    if (target.Player1Id.HasValue ^ target.Player2Id.HasValue)
                    {
                        target.Status = MatchStatus.Walkover;
                        target.WinnerId = target.Player1Id ?? target.Player2Id;
                        changed = true;
                    }
                    else if (!target.Player1Id.HasValue && !target.Player2Id.HasValue)
                    {
                        target.Status = MatchStatus.Cancelled;
                        changed = true;
                    }
                }
            }
        }

        private static bool IsTargetSlotResolved(
            IEnumerable<Match> matches,
            Match target,
            bool player1Slot)
        {
            if (player1Slot ? target.Player1Id.HasValue : target.Player2Id.HasValue)
            {
                return true;
            }

            var sources = matches.Where(source =>
                    (ReferenceEquals(source.NextMatch, target) && source.IsNextMatchPlayer1 == player1Slot) ||
                    (ReferenceEquals(source.NextLoserMatch, target) && source.IsNextLoserMatchPlayer1 == player1Slot))
                .ToList();
            return sources.Count > 0 && sources.All(IsResolvedBracketSource);
        }

        private static bool AssignPlayer(Match match, bool player1Slot, int entrantId)
        {
            if (player1Slot)
            {
                if (match.Player1Id == entrantId) return false;
                if (match.Player1Id.HasValue)
                    throw new InvalidOperationException("Nhánh đấu cố gắng ghi hai đấu thủ vào cùng một vị trí.");
                match.Player1Id = entrantId;
                return true;
            }

            if (match.Player2Id == entrantId) return false;
            if (match.Player2Id.HasValue)
                throw new InvalidOperationException("Nhánh đấu cố gắng ghi hai đấu thủ vào cùng một vị trí.");
            match.Player2Id = entrantId;
            return true;
        }

        private static bool IsResolvedBracketSource(Match match) =>
            IsFinalResult(match) || match.Status == MatchStatus.Cancelled;

        private static int? ResolveWinnerId(Match match)
        {
            if (match.WinnerId.HasValue) return match.WinnerId;
            if (match.Player1Score == match.Player2Score) return null;
            return match.Player1Score > match.Player2Score ? match.Player1Id : match.Player2Id;
        }

        private static int? ResolveLoserId(Match match, int? winnerId)
        {
            if (!winnerId.HasValue) return null;
            return match.Player1Id == winnerId ? match.Player2Id : match.Player1Id;
        }

        private async Task EnsureEntrantsBelongToTournamentAsync(
            int tournamentId,
            IReadOnlyCollection<TournamentEntrant> entrants)
        {
            if (entrants.Any(entrant => entrant.TournamentId != tournamentId))
            {
                throw new InvalidOperationException("Danh sách entrant chứa dữ liệu của giải khác.");
            }

            var entrantIds = entrants.Select(entrant => entrant.Id).Where(id => id > 0).Distinct().ToList();
            if (entrantIds.Count == 0) return;

            var persistedCount = await _context.TournamentEntrants.CountAsync(entrant =>
                entrantIds.Contains(entrant.Id) && entrant.TournamentId == tournamentId);
            if (persistedCount != entrantIds.Count)
            {
                throw new InvalidOperationException("Danh sách entrant không thuộc cùng giải với vòng đấu.");
            }
        }

        private static bool IsFinalResult(Match match) =>
            match.Status is MatchStatus.Confirmed or MatchStatus.Completed or MatchStatus.Walkover;

        private static int? ParseSwissRound(string? bracketNode)
        {
            if (string.IsNullOrWhiteSpace(bracketNode) || !bracketNode.StartsWith("SW-R", StringComparison.Ordinal))
            {
                return null;
            }

            var roundText = bracketNode[4..].Split('-', 2)[0];
            return int.TryParse(roundText, out var round) && round > 0 ? round : null;
        }
    }
}

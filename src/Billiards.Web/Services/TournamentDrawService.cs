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

        public TournamentDrawService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<List<TournamentGroup>> GenerateGroupsAsync(int stageId, int numberOfGroups, List<TournamentEntrant> entrants)
        {
            var stage = await _context.TournamentStages.FindAsync(stageId);
            if (stage == null) return new List<TournamentGroup>();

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

            var groups = await _context.TournamentGroups
                .Include(g => g.Members)
                .Where(g => g.StageId == stageId)
                .ToListAsync();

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

            _context.Matches.AddRange(matches);
            await _context.SaveChangesAsync();

            return matches;
        }

        public async Task<List<Match>> GenerateLeagueMatchesAsync(int stageId, List<TournamentEntrant> participants)
        {
            var stage = await _context.TournamentStages.FindAsync(stageId);
            if (stage == null || participants.Count < 2) return new List<Match>();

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

            _context.Matches.AddRange(matches);
            await _context.SaveChangesAsync();
            return matches;
        }

        public async Task<List<Match>> GenerateSwissPairingsAsync(int stageId)
        {
            var stage = await _context.TournamentStages.FindAsync(stageId);
            if (stage == null) return new List<Match>();

            var entrants = await _context.TournamentEntrants.Where(e => e.TournamentId == stage.TournamentId).ToListAsync();
            var matches = await _context.Matches.Where(m => m.StageId == stageId).ToListAsync();

            var standings = entrants.Select(e => new 
            {
                EntrantId = e.Id,
                Points = matches.Where(m => m.WinnerId == e.Id).Count(),
                Opponents = matches.Where(m => m.Player1Id == e.Id && m.Player2Id.HasValue).Select(m => m.Player2Id.Value)
                            .Union(matches.Where(m => m.Player2Id == e.Id && m.Player1Id.HasValue).Select(m => m.Player1Id.Value)).ToList()
            }).OrderByDescending(x => x.Points).ToList();

            var newMatches = new List<Match>();
            var paired = new HashSet<int>();
            int roundNum = 1;
            if (matches.Any()) 
            {
                var lastNode = matches.Last().BracketNode;
                if (lastNode != null && lastNode.StartsWith("SW-R"))
                {
                    if (int.TryParse(lastNode.Substring(4).Split('-')[0], out int r)) roundNum = r + 1;
                }
            }
            
            for (int i = 0; i < standings.Count; i++)
            {
                if (paired.Contains(standings[i].EntrantId)) continue;
                
                int p1 = standings[i].EntrantId;
                int? p2 = null;

                for (int j = i + 1; j < standings.Count; j++)
                {
                    if (!paired.Contains(standings[j].EntrantId) && !standings[i].Opponents.Contains(standings[j].EntrantId))
                    {
                        p2 = standings[j].EntrantId;
                        break;
                    }
                }

                if (p2.HasValue)
                {
                    paired.Add(p1);
                    paired.Add(p2.Value);
                    newMatches.Add(new Match
                    {
                        TournamentId = stage.TournamentId,
                        StageId = stage.Id,
                        Player1Id = p1,
                        Player2Id = p2.Value,
                        Status = MatchStatus.Scheduled,
                        BracketNode = $"SW-R{roundNum}-M{newMatches.Count + 1}"
                    });
                }
                else
                {
                    // Fallback: pair with closest available even if rematch
                    for (int j = i + 1; j < standings.Count; j++)
                    {
                        if (!paired.Contains(standings[j].EntrantId))
                        {
                            p2 = standings[j].EntrantId;
                            break;
                        }
                    }
                    if (p2.HasValue)
                    {
                        paired.Add(p1);
                        paired.Add(p2.Value);
                        newMatches.Add(new Match
                        {
                            TournamentId = stage.TournamentId,
                            StageId = stage.Id,
                            Player1Id = p1,
                            Player2Id = p2.Value,
                            Status = MatchStatus.Scheduled,
                            BracketNode = $"SW-R{roundNum}-M{newMatches.Count + 1}"
                        });
                    }
                    else
                    {
                        newMatches.Add(new Match
                        {
                            TournamentId = stage.TournamentId,
                            StageId = stage.Id,
                            Player1Id = p1,
                            Player2Id = null,
                            WinnerId = p1,
                            Status = MatchStatus.Walkover,
                            BracketNode = $"SW-R{roundNum}-M{newMatches.Count + 1}"
                        });
                        paired.Add(p1);
                    }
                }
            }

            _context.Matches.AddRange(newMatches);
            await _context.SaveChangesAsync();
            return newMatches;
        }

        public List<Match> GenerateKnockoutBracket(TournamentStage stage, List<TournamentEntrant> participants)
        {
            if (stage.Type == StageType.DoubleElimination)
            {
                return GenerateDoubleEliminationBracket(stage, participants);
            }

            var matches = new List<Match>();
            if (participants.Count < 2) return matches;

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

            foreach (var m in matches.Where(x => x.Status == MatchStatus.Walkover && x.WinnerId.HasValue))
            {
                if (m.NextMatch != null)
                {
                    if (m.IsNextMatchPlayer1) m.NextMatch.Player1Id = m.WinnerId;
                    else m.NextMatch.Player2Id = m.WinnerId;
                }
            }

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

            return matches;
        }

        private List<Match> GenerateDoubleEliminationBracket(TournamentStage stage, List<TournamentEntrant> participants)
        {
            var matches = new List<Match>();
            if (participants.Count < 2) return matches;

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

            foreach (var m in matches.Where(x => x.Status == MatchStatus.Walkover && x.WinnerId.HasValue))
            {
                if (m.NextMatch != null)
                {
                    if (m.IsNextMatchPlayer1) m.NextMatch.Player1Id = m.WinnerId;
                    else m.NextMatch.Player2Id = m.WinnerId;
                }
                
                // For Double Elimination, if there's a walkover, the "loser" is null, so we don't need to push null to Loser Bracket,
                // but just in case, we can push it if needed. However, since the player is null, leaving the LB match empty is correct.
            }

            return matches;
        }

        public async Task<List<Match>> GenerateGroupToBracketAsync(int groupStageId, int knockoutStageId, int advancePerGroup, string advanceFormat = null)
        {
            var groupStage = await _context.TournamentStages.FindAsync(groupStageId);
            var knockoutStage = await _context.TournamentStages.FindAsync(knockoutStageId);
            
            if (groupStage == null || knockoutStage == null) return new List<Match>();

            var groups = await _context.TournamentGroups
                .Include(g => g.Members)
                .Where(g => g.StageId == groupStageId)
                .OrderBy(g => g.Name)
                .ToListAsync();

            var matches = await _context.Matches
                .Where(m => m.StageId == groupStageId && m.Status == MatchStatus.Confirmed)
                .ToListAsync();

            // Calculate standings
            var standings = new Dictionary<int, List<GroupMember>>();
            var allRankings = new List<(GroupMember Member, int GroupIndex, int RankInGroup)>();

            for (int i = 0; i < groups.Count; i++)
            {
                var group = groups[i];
                var groupMatches = matches.Where(m => m.GroupId == group.Id).ToList();
                foreach (var member in group.Members)
                {
                    var wonMatches = groupMatches.Count(m => m.WinnerId == member.EntrantId);
                    var rackDiff = groupMatches.Where(m => m.Player1Id == member.EntrantId || m.Player2Id == member.EntrantId)
                        .Sum(m => m.Player1Id == member.EntrantId ? m.Player1Score - m.Player2Score : m.Player2Score - m.Player1Score);
                    
                    member.Points = wonMatches;
                    member.GamesWon = rackDiff; 
                }

                var sorted = group.Members
                    .OrderByDescending(m => m.Points)
                    .ThenByDescending(m => m.GamesWon)
                    .ToList();
                
                standings[group.Id] = sorted;
                
                for (int rank = 0; rank < sorted.Count; rank++)
                {
                    allRankings.Add((sorted[rank], i, rank + 1));
                }
            }

            var advancingEntrants = new List<TournamentEntrant>();
            
            async Task<TournamentEntrant> GetEntrant(GroupMember m) => m == null ? null : await _context.TournamentEntrants.FindAsync(m.EntrantId);

            List<GroupMember> GetBestFromCrossGroup(int rankInGroup, int count)
            {
                return allRankings.Where(x => x.RankInGroup == rankInGroup)
                    .OrderByDescending(x => x.Member.Points)
                    .ThenByDescending(x => x.Member.GamesWon)
                    .Take(count)
                    .Select(x => x.Member)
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
            
            var generatedMatches = GenerateKnockoutBracket(knockoutStage, advancingEntrants);
            _context.Matches.AddRange(generatedMatches);
            await _context.SaveChangesAsync();
            return generatedMatches;
        }

        public async Task<List<TournamentEntrant>> PairRandomDoublesAsync(int tournamentId)
        {
            var tournament = await _context.Tournaments.FindAsync(tournamentId);
            if (tournament == null) return new List<TournamentEntrant>();

            var singleEntrants = await _context.TournamentEntrants
                .Include(e => e.Members).ThenInclude(m => m.Athlete)
                .Where(e => e.TournamentId == tournamentId && e.Members.Count == 1)
                .ToListAsync();

            if (!singleEntrants.Any()) return new List<TournamentEntrant>();

            var sortedPool = singleEntrants
                .OrderBy(e => e.FinalTier ?? e.ProposedTier)
                .ThenByDescending(e => e.RatingSnapshot)
                .ToList();

            var pairedEntrants = new List<TournamentEntrant>();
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
            }

            _context.TournamentEntrants.RemoveRange(singleEntrants);
            _context.TournamentEntrants.AddRange(pairedEntrants);

            await _context.SaveChangesAsync();
            return pairedEntrants;
        }
    }
}

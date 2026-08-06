using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Microsoft.AspNetCore.Authorization;

namespace Billiards.Web.Pages.Management.Tournaments
{
    // [Authorize(Roles = "Admin,Organizer")]
    public class ScheduleModel : PageModel
    {
        private readonly AppDbContext _context;

        public ScheduleModel(AppDbContext context)
        {
            _context = context;
        }

        public Tournament Tournament { get; set; } = null!;
        public List<Match> Matches { get; set; } = new();

        // Used for the UI form binding
        [BindProperty]
        public Dictionary<int, DateTime?> ScheduledTimes { get; set; } = new();

        [BindProperty]
        public Dictionary<int, string> TableNames { get; set; } = new();

        [BindProperty]
        public DateTime AutoStartDate { get; set; } = DateTime.Today.AddDays(1);

        [BindProperty]
        public TimeSpan AutoStartTime { get; set; } = new TimeSpan(9, 0, 0); // 09:00 AM

        [BindProperty]
        public bool SkipWeekends { get; set; } = false;

        public async Task<IActionResult> OnGetAsync(int id)
        {
            var t = await _context.Tournaments.FindAsync(id);
            if (t == null) return NotFound();
            Tournament = t;

            await LoadMatchesAsync(id);

            // Populate dictionaries for the form
            foreach (var m in Matches)
            {
                ScheduledTimes[m.Id] = m.ScheduledTimeUtc?.ToLocalTime();
                TableNames[m.Id] = m.TableName ?? "";
            }

            return Page();
        }

        private async Task LoadMatchesAsync(int tournamentId)
        {
            Matches = await _context.Matches
                .Include(m => m.Stage)
                .Include(m => m.Group)
                .Include(m => m.Player1).ThenInclude(p => p.Members).ThenInclude(m => m.Athlete)
                .Include(m => m.Player2).ThenInclude(p => p.Members).ThenInclude(m => m.Athlete)
                .Where(m => m.TournamentId == tournamentId)
                .OrderBy(m => m.Stage.Sequence)
                .ThenBy(m => m.Id)
                .ToListAsync();
        }

        public async Task<IActionResult> OnPostSaveManualAsync(int id)
        {
            var matches = await _context.Matches.Where(m => m.TournamentId == id).ToListAsync();
            
            foreach (var m in matches)
            {
                if (ScheduledTimes.TryGetValue(m.Id, out var localTime))
                {
                    m.ScheduledTimeUtc = localTime?.ToUniversalTime();
                }
                
                if (TableNames.TryGetValue(m.Id, out var tableName))
                {
                    m.TableName = string.IsNullOrWhiteSpace(tableName) ? null : tableName.Trim();
                }
            }

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Đã lưu lịch thi đấu thủ công thành công!";
            return RedirectToPage(new { id });
        }

        public async Task<IActionResult> OnPostAutoScheduleAsync(int id)
        {
            var matches = await _context.Matches
                .Include(m => m.Stage)
                .Where(m => m.TournamentId == id)
                .OrderBy(m => m.Stage.Sequence)
                .ThenBy(m => m.Id)
                .ToListAsync();

            if (!matches.Any())
            {
                TempData["ErrorMessage"] = "Chưa có trận đấu nào để xếp lịch.";
                return RedirectToPage(new { id });
            }

            // Algorithm: 1 Lượt trận / Ngày
            int currentGlobalRound = 0;
            DateTime currentDate = AutoStartDate;
            
            if (SkipWeekends)
            {
                while (currentDate.DayOfWeek == DayOfWeek.Saturday || currentDate.DayOfWeek == DayOfWeek.Sunday)
                {
                    currentDate = currentDate.AddDays(1);
                }
            }
            
            void AdvanceDate()
            {
                currentDate = currentDate.AddDays(1);
                if (SkipWeekends)
                {
                    while (currentDate.DayOfWeek == DayOfWeek.Saturday || currentDate.DayOfWeek == DayOfWeek.Sunday)
                    {
                        currentDate = currentDate.AddDays(1);
                    }
                }
            }
            
            var stages = matches.GroupBy(m => m.StageId).OrderBy(g => g.First().Stage.Sequence).ToList();

            foreach (var stageGroup in stages)
            {
                var stageType = stageGroup.First().Stage.Type;
                
                if (stageType == StageType.RoundRobin || stageType == StageType.SwissSystem)
                {
                    // Group/Swiss Stage
                    var entrantMatchCounts = new Dictionary<int, int>();
                    var roundMatches = new Dictionary<int, List<Match>>();
                    
                    foreach (var m in stageGroup)
                    {
                        int p1Id = m.Player1Id ?? -1;
                        int p2Id = m.Player2Id ?? -2; // Dummy ID if null to avoid collision

                        int r1 = entrantMatchCounts.ContainsKey(p1Id) ? entrantMatchCounts[p1Id] + 1 : 1;
                        int r2 = entrantMatchCounts.ContainsKey(p2Id) ? entrantMatchCounts[p2Id] + 1 : 1;
                        int round = Math.Max(r1, r2);

                        entrantMatchCounts[p1Id] = round;
                        entrantMatchCounts[p2Id] = round;
                        
                        if (!roundMatches.ContainsKey(round)) roundMatches[round] = new List<Match>();
                        roundMatches[round].Add(m);
                    }

                    // Assign dates
                    int maxStageRound = roundMatches.Keys.DefaultIfEmpty(0).Max();
                    for (int r = 1; r <= maxStageRound; r++)
                    {
                        currentGlobalRound++;
                        if (roundMatches.ContainsKey(r))
                        {
                            var utcTime = currentDate.Add(AutoStartTime).ToUniversalTime();
                            
                            foreach (var m in roundMatches[r])
                            {
                                m.ScheduledTimeUtc = utcTime;
                            }
                        }
                        AdvanceDate();
                    }
                }
                else
                {
                    // Knockout Stage
                    var groupedByPrefix = stageGroup.GroupBy(m => 
                    {
                        if (string.IsNullOrEmpty(m.BracketNode)) return "UNKNOWN";
                        var parts = m.BracketNode.Split('-');
                        
                        if (m.BracketNode.StartsWith("GF")) return "GF";
                        if (m.BracketNode == "3RD") return "3RD";
                        
                        if (m.BracketNode.StartsWith("W-") || m.BracketNode.StartsWith("L-") || m.BracketNode.StartsWith("SW-"))
                        {
                            return $"{parts[0]}-{parts[1]}";
                        }
                        
                        if (m.BracketNode.StartsWith("R")) return parts[0];
                        
                        return "UNKNOWN";
                    }).ToList();

                    var orderedGroups = groupedByPrefix.OrderBy(g => 
                    {
                        var key = g.Key;
                        int roundNum = 0;
                        int typeWeight = 0; // 0: R, 1: W-R, 2: L-R, 3: GF, 4: 3RD
                        
                        if (key.Contains("R") && !key.StartsWith("3RD"))
                        {
                            var rStr = key.Split('-').Last().Replace("R", "");
                            int.TryParse(rStr, out roundNum);
                            
                            if (key.StartsWith("W-")) typeWeight = 1;
                            else if (key.StartsWith("L-")) typeWeight = 2;
                        }
                        else if (key == "3RD") typeWeight = 4;
                        else if (key == "GF") typeWeight = 3;
                        
                        return (roundNum * 10) + typeWeight;
                    }).ToList();

                    foreach (var g in orderedGroups)
                    {
                        currentGlobalRound++;
                        var utcTime = currentDate.Add(AutoStartTime).ToUniversalTime();
                        
                        foreach (var m in g)
                        {
                            m.ScheduledTimeUtc = utcTime;
                        }
                        AdvanceDate();
                    }
                }
            }

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Đã xếp lịch tự động thành công cho {matches.Count} trận đấu trong {currentGlobalRound} ngày!";
            return RedirectToPage(new { id });
        }
    }
}

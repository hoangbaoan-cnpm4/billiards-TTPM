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
using Billiards.Web.Services;

namespace Billiards.Web.Pages.Management.Tournaments
{
    public class ScheduleModel : PageModel
    {
        private readonly AppDbContext _context;
        private readonly IScheduleService _scheduleService;
        private readonly TournamentTimeZone _tournamentTimeZone;

        public ScheduleModel(
            AppDbContext context,
            IScheduleService scheduleService,
            TournamentTimeZone tournamentTimeZone)
        {
            _context = context;
            _scheduleService = scheduleService;
            _tournamentTimeZone = tournamentTimeZone;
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
                ScheduledTimes[m.Id] = m.ScheduledTimeUtc.HasValue
                    ? _tournamentTimeZone.ToLocal(m.ScheduledTimeUtc.Value)
                    : null;
                TableNames[m.Id] = m.TableName ?? "";
            }

            return Page();
        }

        private async Task LoadMatchesAsync(int tournamentId)
        {
            Matches = await _context.Matches
                .Include(m => m.Stage)
                .Include(m => m.Group)
                .Include(m => m.Player1!).ThenInclude(p => p.Members).ThenInclude(m => m.Athlete)
                .Include(m => m.Player2!).ThenInclude(p => p.Members).ThenInclude(m => m.Athlete)
                .Where(m => m.TournamentId == tournamentId)
                .OrderBy(m => m.Stage.Sequence)
                .ThenBy(m => m.Id)
                .ToListAsync();
        }

        public async Task<IActionResult> OnPostSaveManualAsync(int id)
        {
            var matches = await _context.Matches
                .AsNoTracking()
                .Where(match => match.TournamentId == id)
                .ToListAsync();
            List<MatchScheduleUpdate> updates;
            try
            {
                updates = matches.Select(match => new MatchScheduleUpdate(
                    match.Id,
                    ScheduledTimes.TryGetValue(match.Id, out var localTime)
                        ? localTime.HasValue
                            ? _tournamentTimeZone.ToUtc(localTime.Value)
                            : null
                        : match.ScheduledTimeUtc,
                    TableNames.TryGetValue(match.Id, out var tableName)
                        ? tableName
                        : match.TableName)).ToList();
            }
            catch (ArgumentException exception)
            {
                TempData["ErrorMessage"] = exception.Message;
                return RedirectToPage(new { id });
            }
            var conflicts = await _scheduleService.ApplyAsync(id, updates);
            if (conflicts.Count > 0)
            {
                TempData["ErrorMessage"] = string.Join(" ", conflicts.Take(5).Select(conflict => conflict.Message));
                return RedirectToPage(new { id });
            }
            TempData["SuccessMessage"] = "Đã lưu lịch thi đấu thủ công thành công!";
            return RedirectToPage(new { id });
        }

        public async Task<IActionResult> OnPostAutoScheduleAsync(int id)
        {
            var matches = await _context.Matches
                .AsNoTracking()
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
                        var participantIds = new[] { m.Player1Id, m.Player2Id }
                            .Where(id => id.HasValue)
                            .Select(id => id!.Value)
                            .Distinct()
                            .ToList();
                        var round = participantIds
                            .Select(participantId => entrantMatchCounts.GetValueOrDefault(participantId) + 1)
                            .DefaultIfEmpty(1)
                            .Max();

                        foreach (var participantId in participantIds)
                        {
                            entrantMatchCounts[participantId] = round;
                        }
                        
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
                            var utcTime = _tournamentTimeZone.ToUtc(currentDate.Add(AutoStartTime));
                            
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
                        else if (key == "GF") return 10_000;
                        else if (key == "3RD") return 10_001;
                        
                        return (roundNum * 10) + typeWeight;
                    }).ToList();

                    foreach (var g in orderedGroups)
                    {
                        currentGlobalRound++;
                        var utcTime = _tournamentTimeZone.ToUtc(currentDate.Add(AutoStartTime));
                        
                        foreach (var m in g)
                        {
                            m.ScheduledTimeUtc = utcTime;
                        }
                        AdvanceDate();
                    }
                }
            }

            var updates = matches.Select(match => new MatchScheduleUpdate(
                match.Id,
                match.ScheduledTimeUtc,
                match.TableName));
            var conflicts = await _scheduleService.ApplyAsync(id, updates);
            if (conflicts.Count > 0)
            {
                TempData["ErrorMessage"] = string.Join(" ", conflicts.Take(5).Select(conflict => conflict.Message));
                return RedirectToPage(new { id });
            }
            TempData["SuccessMessage"] = $"Đã xếp lịch tự động thành công cho {matches.Count} trận đấu trong {currentGlobalRound} ngày!";
            return RedirectToPage(new { id });
        }

        public DateTime ToTournamentLocal(DateTime utc) => _tournamentTimeZone.ToLocal(utc);
    }
}

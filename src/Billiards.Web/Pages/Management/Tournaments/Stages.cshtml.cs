using System.ComponentModel.DataAnnotations;
using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Billiards.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Billiards.Web.Pages.Management.Tournaments
{
    public class StagesModel : PageModel
    {
        private readonly AppDbContext _context;
        private readonly ITournamentDrawService _drawService;
        private readonly IAuditLogService _auditLogService;

        public StagesModel(AppDbContext context, ITournamentDrawService drawService, IAuditLogService auditLogService)
        {
            _context = context;
            _drawService = drawService;
            _auditLogService = auditLogService;
        }

        public Tournament Tournament { get; set; } = null!;
        public IList<TournamentStage> Stages { get; set; } = new List<TournamentStage>();
        
        public int EntrantCount { get; set; }
        public string SmartSuggestion { get; set; } = string.Empty;

        [BindProperty]
        public InputModel Input { get; set; } = new();

        public class InputModel
        {
            [Required]
            public string Name { get; set; } = string.Empty;

            [Required]
            public StageType Type { get; set; }

            public int Sequence { get; set; }

            public int? GroupCount { get; set; }
            
            public int? ParticipantsToAdvancePerGroup { get; set; }

            public int Race { get; set; } = 7;
            public bool HasThirdPlaceMatch { get; set; } = false;

            public BreakRule BreakRule { get; set; } = BreakRule.AlternateBreaks;
            public bool WinByTwo { get; set; } = false;
            public int MaxRace { get; set; } = 9;
            public int CycleCount { get; set; } = 1;

            public int PointsForWin { get; set; } = 3;
            public int PointsForDraw { get; set; } = 1;
            public int PointsForLoss { get; set; } = 0;
            public int PointsForWalkover { get; set; } = 3;
            public TieBreakerRule TieBreakerRule { get; set; } = TieBreakerRule.GameDifference;
        }

        public async Task<IActionResult> OnGetAsync(int id)
        {
            var tournament = await _context.Tournaments.FindAsync(id);
            if (tournament == null) return NotFound();

            Tournament = tournament;
            
            Stages = await _context.TournamentStages
                .Where(s => s.TournamentId == id)
                .OrderBy(s => s.Sequence)
                .ToListAsync();

            EntrantCount = await _context.TournamentEntrants.CountAsync(e => e.TournamentId == id);
            SmartSuggestion = GenerateSmartSuggestion(EntrantCount);

            Input.Sequence = Stages.Count + 1;

            return Page();
        }

        private string GenerateSmartSuggestion(int count)
        {
            if (count == 0) return string.Empty;
            if (count < 4) return $"Hệ thống nhận thấy giải đấu chỉ có <strong>{count} VĐV</strong>. Bạn nên chọn thể thức <strong>Vòng tròn tính điểm (Round Robin)</strong> để mọi người được cọ xát nhiều nhất.";

            bool isPowerOfTwo = (count & (count - 1)) == 0;
            if (isPowerOfTwo)
            {
                return $"Tuyệt vời! Giải đấu có <strong>{count} VĐV</strong> là một con số chuẩn (Lũy thừa của 2). Bạn hãy tự tin chọn <strong>Loại trực tiếp (Single Elimination)</strong> hoặc <strong>Nhánh thắng - Nhánh thua (Double Elimination)</strong>. Sẽ không có VĐV nào bị rơi vào vị trí Trống (Bye)!";
            }

            int nextPower = 1;
            while (nextPower < count) nextPower *= 2;
            int byes = nextPower - count;

            string html = $"Hệ thống nhận thấy có <strong>{count} VĐV</strong>. Nếu đánh Loại trực tiếp, sơ đồ sẽ phải tạo ở mức {nextPower}, dẫn đến có <strong>{byes} VĐV được đặc cách (Bye)</strong>. <br/>💡 <strong>Gợi ý thông minh:</strong> ";

            if (count >= 5 && count <= 12)
            {
                html += "Nên tổ chức <strong>Vòng Bảng</strong> (2 hoặc 3 bảng), sau đó lấy 4 hoặc 8 người vào nhánh Loại trực tiếp.";
            }
            else if (count >= 13 && count <= 24)
            {
                html += "Nên tổ chức <strong>Vòng Bảng</strong> (4 bảng), mỗi bảng lấy 2 người đi tiếp vào Tứ Kết (Top 8) Loại trực tiếp.";
            }
            else
            {
                html += "Nên ưu tiên thể thức <strong>Nhánh thắng - Nhánh thua (Double Elimination)</strong> để tăng cơ hội thi đấu cho mọi người, bù đắp việc bốc thăm đặc cách.";
            }

            return html;
        }

        public async Task<IActionResult> OnPostAddStageAsync(int id)
        {
            if (!ModelState.IsValid) return RedirectToPage(new { id });

            _context.TournamentStages.Add(new TournamentStage
            {
                TournamentId = id,
                Name = Input.Name,
                Type = Input.Type,
                Sequence = Input.Sequence,
                GroupCount = Input.GroupCount,
                ParticipantsToAdvancePerGroup = Input.ParticipantsToAdvancePerGroup,
                Race = Input.Race,
                HasThirdPlaceMatch = Input.HasThirdPlaceMatch,
                PointsForWin = Input.PointsForWin,
                PointsForDraw = Input.PointsForDraw,
                PointsForLoss = Input.PointsForLoss,
                PointsForWalkover = Input.PointsForWalkover,
                TieBreakerRule = Input.TieBreakerRule,
                BreakRule = Input.BreakRule,
                WinByTwo = Input.WinByTwo,
                MaxRace = Input.MaxRace,
                CycleCount = Input.CycleCount
            });

            await _context.SaveChangesAsync();
            return RedirectToPage(new { id });
        }

        public async Task<IActionResult> OnPostDeleteStageAsync(int id, int stageId)
        {
            var stage = await _context.TournamentStages.FindAsync(stageId);
            if (stage != null && stage.TournamentId == id)
            {
                var matches = await _context.Matches.Where(m => m.StageId == stageId).ToListAsync();
                _context.Matches.RemoveRange(matches);

                var groups = await _context.TournamentGroups.Where(g => g.StageId == stageId).ToListAsync();
                var groupIds = groups.Select(g => g.Id).ToList();
                
                if (groupIds.Any())
                {
                    var groupMembers = await _context.GroupMembers.Where(m => groupIds.Contains(m.GroupId)).ToListAsync();
                    _context.GroupMembers.RemoveRange(groupMembers);
                }

                _context.TournamentGroups.RemoveRange(groups);

                _context.TournamentStages.Remove(stage);
                await _context.SaveChangesAsync();
                
                await _auditLogService.LogAsync("DELETE_STAGE", "TournamentStage", stage.Id.ToString(), $"Deleted stage {stage.Name} from tournament {id}");
            }
            return RedirectToPage(new { id });
        }

        public async Task<IActionResult> OnPostGenerateKnockoutAsync(int id, int stageId)
        {
            var stage = await _context.TournamentStages.FindAsync(stageId);
            if (stage == null || (stage.Type != StageType.SingleElimination && stage.Type != StageType.DoubleElimination)) return RedirectToPage(new { id });

            // Check if matches already exist
            bool hasMatches = await _context.Matches.AnyAsync(m => m.StageId == stageId);
            if (hasMatches) return RedirectToPage(new { id });

            var entrants = await _context.TournamentEntrants
                .Where(e => e.TournamentId == id)
                // For POC, we just order them by tier and rating
                .OrderBy(e => e.FinalTier ?? 99)
                .ThenByDescending(e => e.RatingSnapshot)
                .ToListAsync();

            var matches = _drawService.GenerateKnockoutBracket(stage, entrants);
            _context.Matches.AddRange(matches);
            await _context.SaveChangesAsync();

            return RedirectToPage(new { id });
        }

        public async Task<IActionResult> OnPostGenerateSwissAsync(int id, int stageId)
        {
            var stage = await _context.TournamentStages.FindAsync(stageId);
            if (stage == null || stage.Type != StageType.SwissSystem) return RedirectToPage(new { id });

            await _drawService.GenerateSwissPairingsAsync(stageId);

            return RedirectToPage(new { id });
        }
    }
}

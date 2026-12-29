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
            [StringLength(100, MinimumLength = 2)]
            public string Name { get; set; } = string.Empty;

            [Required]
            [EnumDataType(typeof(StageType))]
            public StageType Type { get; set; }

            [Range(1, int.MaxValue)]
            public int Sequence { get; set; }

            [Range(1, 256)]
            public int? GroupCount { get; set; }
            
            [Range(1, 256)]
            public int? ParticipantsToAdvancePerGroup { get; set; }

            [Range(1, int.MaxValue)]
            public int Race { get; set; } = 5;
            public bool HasThirdPlaceMatch { get; set; } = false;

            [EnumDataType(typeof(BreakRule))]
            public BreakRule BreakRule { get; set; } = BreakRule.WinnerBreaks;
            public bool UseTournamentHandicapMatrix { get; set; } = true;
            public bool WinByTwo { get; set; } = false;
            [Range(1, int.MaxValue)]
            public int MaxRace { get; set; } = 9;
            [Range(1, int.MaxValue)]
            public int CycleCount { get; set; } = 1;

            [Range(0, 1000)] public int PointsForWin { get; set; } = 3;
            [Range(0, 1000)] public int PointsForDraw { get; set; } = 1;
            [Range(0, 1000)] public int PointsForLoss { get; set; } = 0;
            [Range(0, 1000)] public int PointsForWalkover { get; set; } = 3;
            [EnumDataType(typeof(TieBreakerRule))]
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
            if (Stages.LastOrDefault() is { } lastStage)
            {
                Input.Race = lastStage.Race;
                Input.BreakRule = lastStage.BreakRule;
                Input.UseTournamentHandicapMatrix = lastStage.UseTournamentHandicapMatrix;
                Input.WinByTwo = lastStage.WinByTwo;
                Input.MaxRace = lastStage.MaxRace ?? lastStage.Race;
                Input.PointsForWin = lastStage.PointsForWin;
                Input.PointsForDraw = lastStage.PointsForDraw;
                Input.PointsForLoss = lastStage.PointsForLoss;
                Input.PointsForWalkover = lastStage.PointsForWalkover;
                Input.TieBreakerRule = lastStage.TieBreakerRule;
            }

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
            if (!await _context.Tournaments.AnyAsync(tournament => tournament.Id == id))
            {
                return NotFound();
            }

            if (!Enum.IsDefined(Input.Type) || !Enum.IsDefined(Input.BreakRule) || !Enum.IsDefined(Input.TieBreakerRule))
            {
                ModelState.AddModelError(string.Empty, "Thể thức hoặc luật phá bóng không hợp lệ.");
            }

            if (Input.MaxRace < Input.Race)
            {
                ModelState.AddModelError(string.Empty, "Chạm tối đa không được nhỏ hơn mức chạm.");
            }

            if (Input.Type is StageType.RoundRobin or StageType.GroupToSingleElimination &&
                (!Input.GroupCount.HasValue || !Input.ParticipantsToAdvancePerGroup.HasValue))
            {
                ModelState.AddModelError(string.Empty, "Vòng bảng phải có số bảng và số người đi tiếp mỗi bảng.");
            }

            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = string.Join(" ", ModelState.Values
                    .SelectMany(value => value.Errors)
                    .Select(error => error.ErrorMessage)
                    .Where(message => !string.IsNullOrWhiteSpace(message)));
                return RedirectToPage(new { id });
            }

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
                UseTournamentHandicapMatrix = Input.UseTournamentHandicapMatrix,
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
            var stage = await _context.TournamentStages.SingleOrDefaultAsync(item =>
                item.Id == stageId && item.TournamentId == id);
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

            try
            {
                var matches = await _drawService.GenerateKnockoutBracketAsync(stage, entrants);
                _context.Matches.AddRange(matches);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Đã tạo bracket loại trực tiếp.";
            }
            catch (InvalidOperationException exception)
            {
                TempData["ErrorMessage"] = exception.Message;
            }

            return RedirectToPage(new { id });
        }

        public async Task<IActionResult> OnPostGenerateSwissAsync(int id, int stageId)
        {
            var stage = await _context.TournamentStages.SingleOrDefaultAsync(item =>
                item.Id == stageId && item.TournamentId == id);
            if (stage == null || stage.Type != StageType.SwissSystem) return RedirectToPage(new { id });

            try
            {
                await _drawService.GenerateSwissPairingsAsync(stageId);
                TempData["SuccessMessage"] = "Đã ghép vòng Swiss tiếp theo.";
            }
            catch (InvalidOperationException exception)
            {
                TempData["ErrorMessage"] = exception.Message;
            }

            return RedirectToPage(new { id });
        }
    }
}

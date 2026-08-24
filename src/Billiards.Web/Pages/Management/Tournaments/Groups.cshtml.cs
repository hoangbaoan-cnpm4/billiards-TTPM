using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Billiards.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Billiards.Web.Pages.Management.Tournaments
{
    public class GroupsModel : PageModel
    {
        private readonly AppDbContext _context;
        private readonly ITournamentDrawService _drawService;
        private readonly IStandingsService _standingsService;

        public GroupsModel(
            AppDbContext context,
            ITournamentDrawService drawService,
            IStandingsService standingsService)
        {
            _context = context;
            _drawService = drawService;
            _standingsService = standingsService;
        }

        public Tournament Tournament { get; set; } = null!;
        public TournamentStage Stage { get; set; } = null!;
        public TournamentStage? NextStage { get; set; }
        public List<TournamentGroup> Groups { get; set; } = new List<TournamentGroup>();
        public List<Match> Matches { get; set; } = new List<Match>();
        public Dictionary<int, IReadOnlyList<StandingEntry>> GroupStandings { get; set; } = new();

        public async Task<IActionResult> OnGetAsync(int id, int? stageId)
        {
            var tournament = await _context.Tournaments.FindAsync(id);
            if (tournament == null) return NotFound();
            Tournament = tournament;

            TournamentStage? stage;
            if (stageId.HasValue && stageId > 0)
            {
                stage = await _context.TournamentStages.SingleOrDefaultAsync(item =>
                    item.Id == stageId.Value && item.TournamentId == id);
            }
            else
            {
                stage = await _context.TournamentStages
                    .Where(s => s.TournamentId == id && (s.Type == StageType.RoundRobin || s.Type == StageType.GroupToSingleElimination))
                    .OrderBy(s => s.Sequence)
                    .FirstOrDefaultAsync();
            }

            if (stage == null || stage.TournamentId != id) 
            {
                TempData["ErrorMessage"] = "Không tìm thấy vòng bảng. Vui lòng tạo Vòng đấu (loại Vòng bảng) trước.";
                return RedirectToPage("Stages", new { id });
            }
            Stage = stage;

            NextStage = await _context.TournamentStages
                .Where(s => s.TournamentId == id && s.Sequence > stage.Sequence)
                .OrderBy(s => s.Sequence)
                .FirstOrDefaultAsync();

            Groups = await _context.TournamentGroups
                .AsNoTracking()
                .Include(g => g.Members).ThenInclude(m => m.Entrant).ThenInclude(e => e.Members).ThenInclude(mem => mem.Athlete)
                .Where(g => g.StageId == stage.Id)
                .OrderBy(g => g.Name)
                .ToListAsync();

            Matches = await _context.Matches
                .AsNoTracking()
                .Include(m => m.Player1!).ThenInclude(p => p.Members).ThenInclude(mem => mem.Athlete)
                .Include(m => m.Player2!).ThenInclude(p => p.Members).ThenInclude(mem => mem.Athlete)
                .Where(m => m.StageId == stage.Id)
                .ToListAsync();

            foreach (var group in Groups)
            {
                var groupMatches = Matches.Where(m => m.GroupId == group.Id).ToList();
                var standings = _standingsService.Calculate(
                    Stage,
                    group.Members.Select(member => member.Entrant),
                    groupMatches);
                GroupStandings[group.Id] = standings;
                var memberByEntrantId = group.Members.ToDictionary(member => member.EntrantId);

                foreach (var standing in standings)
                {
                    var member = memberByEntrantId[standing.Entrant.Id];
                    member.Points = standing.Points;
                    member.GamesWon = standing.GamesWon;
                    member.GamesLost = standing.GamesLost;
                    member.Rank = standing.Rank;
                }

                group.Members = standings
                    .Select(standing => memberByEntrantId[standing.Entrant.Id])
                    .ToList();
            }

            return Page();
        }

        public async Task<IActionResult> OnPostGenerateGroupsAsync(int id, int stageId)
        {
            var stage = await _context.TournamentStages
                .SingleOrDefaultAsync(item => item.Id == stageId && item.TournamentId == id);
            if (stage == null) return NotFound();

            var entrants = await _context.TournamentEntrants
                .Where(e => e.TournamentId == id)
                .ToListAsync();

            var alreadyGenerated = await _context.TournamentGroups.AnyAsync(group => group.StageId == stageId) ||
                                   await _context.Matches.AnyAsync(match => match.StageId == stageId);
            if (alreadyGenerated)
            {
                TempData["ErrorMessage"] = "Bảng đấu đã tồn tại; hệ thống không tự động xóa dữ liệu cũ để tạo lại.";
                return RedirectToPage(new { id, stageId });
            }

            try
            {
                await _drawService.GenerateGroupsAsync(stageId, stage.GroupCount ?? 2, entrants);
                TempData["SuccessMessage"] = "Đã tạo bảng đấu.";
            }
            catch (InvalidOperationException exception)
            {
                TempData["ErrorMessage"] = exception.Message;
            }

            return RedirectToPage(new { id, stageId });
        }

        public async Task<IActionResult> OnPostGenerateMatchesAsync(int id, int stageId)
        {
            var stageExists = await _context.TournamentStages.AnyAsync(stage =>
                stage.Id == stageId && stage.TournamentId == id);
            if (!stageExists) return NotFound();

            try
            {
                await _drawService.GenerateRoundRobinMatchesAsync(stageId);
                TempData["SuccessMessage"] = "Đã tạo lịch vòng tròn. Nếu lịch đã tồn tại, hệ thống giữ nguyên dữ liệu hiện có.";
            }
            catch (InvalidOperationException exception)
            {
                TempData["ErrorMessage"] = exception.Message;
            }

            return RedirectToPage(new { id, stageId });
        }

        public async Task<IActionResult> OnPostUpdateGroupsAsync(int id, int stageId, [FromForm] Dictionary<int, int> MemberGroups)
        {
            var stage = await _context.TournamentStages
                .SingleOrDefaultAsync(item => item.Id == stageId && item.TournamentId == id);
            if (stage == null) return NotFound();

            var allowedGroupIds = await _context.TournamentGroups
                .Where(group => group.StageId == stageId)
                .Select(group => group.Id)
                .ToListAsync();
            if (MemberGroups.Values.Any(groupId => !allowedGroupIds.Contains(groupId)))
            {
                return BadRequest("Nhóm đích không thuộc vòng đấu hiện tại.");
            }

            // Clear old matches in this stage since groups have changed
            var oldMatches = await _context.Matches.Where(m => m.StageId == stageId).ToListAsync();
            if (oldMatches.Any())
            {
                if (oldMatches.Any(match => match.Status != MatchStatus.Scheduled))
                {
                    TempData["ErrorMessage"] = "Không thể đổi bảng sau khi một trận đã bắt đầu hoặc có kết quả.";
                    return RedirectToPage(new { id, stageId });
                }
                _context.Matches.RemoveRange(oldMatches);
            }

            var memberIds = MemberGroups.Keys.ToList();
            var members = await _context.GroupMembers
                .Where(member => memberIds.Contains(member.Id) && allowedGroupIds.Contains(member.GroupId))
                .ToListAsync();
            if (members.Count != memberIds.Distinct().Count())
            {
                return BadRequest("Thành viên bảng không thuộc vòng đấu hiện tại.");
            }

            foreach (var member in members)
            {
                if (MemberGroups.TryGetValue(member.Id, out int newGroupId))
                {
                    member.GroupId = newGroupId;
                }
            }

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Đã cập nhật danh sách VĐV trong các bảng đấu. Lịch thi đấu (nếu có) đã bị xóa để đảm bảo tính chính xác.";
            
            return RedirectToPage(new { id, stageId });
        }
        
        public async Task<IActionResult> OnPostAdvanceToBracketAsync(int id, int stageId, int knockoutStageId, string advanceFormat)
        {
            string[] allowedFormats = ["2G-4", "2G-8", "3G-4", "3G-8", "4G-4", "4G-8"];
            if (!allowedFormats.Contains(advanceFormat, StringComparer.Ordinal))
            {
                return BadRequest("Cấu hình lấy người từ vòng bảng không hợp lệ.");
            }

            var stage = await _context.TournamentStages
                .SingleOrDefaultAsync(item => item.Id == stageId && item.TournamentId == id);
            if (stage == null) return NotFound();

            var groupCount = await _context.TournamentGroups.CountAsync(group => group.StageId == stageId);
            if (!advanceFormat.StartsWith($"{groupCount}G-", StringComparison.Ordinal))
            {
                return BadRequest("Mẫu đi tiếp được chọn không khớp với số bảng hiện tại.");
            }

            var knockoutStage = await _context.TournamentStages.SingleOrDefaultAsync(item =>
                item.Id == knockoutStageId && item.TournamentId == id);
            if (knockoutStage is null ||
                (knockoutStage.Type != StageType.SingleElimination &&
                 knockoutStage.Type != StageType.DoubleElimination))
            {
                return BadRequest("Vòng đấu loại trực tiếp không thuộc giải hiện tại.");
            }

            var matches = await _context.Matches.Where(m => m.StageId == stageId).ToListAsync();
            if (!matches.Any())
            {
                TempData["ErrorMessage"] = "Vòng bảng chưa có trận đấu nào. Hãy tạo lịch đấu vòng tròn trước.";
                return RedirectToPage(new { id, stageId });
            }

            if (matches.Any(m => m.Status != MatchStatus.Confirmed && m.Status != MatchStatus.Walkover && m.Status != MatchStatus.Completed))
            {
                TempData["ErrorMessage"] = "Không thể đẩy lên Bracket vì vẫn còn trận đấu vòng bảng chưa có kết quả cuối cùng. Vui lòng hoàn tất (Xác nhận) toàn bộ các trận đấu.";
                return RedirectToPage(new { id, stageId });
            }

            try
            {
                await _drawService.GenerateGroupToBracketAsync(stageId, knockoutStageId, stage.ParticipantsToAdvancePerGroup ?? 2, advanceFormat);
            }
            catch (InvalidOperationException exception)
            {
                TempData["ErrorMessage"] = exception.Message;
                return RedirectToPage(new { id, stageId });
            }

            return RedirectToPage("Bracket", new { id, stageId = knockoutStageId });
        }
    }
}

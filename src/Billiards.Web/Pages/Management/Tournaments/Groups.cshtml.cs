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

        public GroupsModel(AppDbContext context, ITournamentDrawService drawService)
        {
            _context = context;
            _drawService = drawService;
        }

        public Tournament Tournament { get; set; } = null!;
        public TournamentStage Stage { get; set; } = null!;
        public TournamentStage? NextStage { get; set; }
        public List<TournamentGroup> Groups { get; set; } = new List<TournamentGroup>();
        public List<Match> Matches { get; set; } = new List<Match>();

        public async Task<IActionResult> OnGetAsync(int id, int? stageId)
        {
            var tournament = await _context.Tournaments.FindAsync(id);
            if (tournament == null) return NotFound();
            Tournament = tournament;

            TournamentStage? stage;
            if (stageId.HasValue && stageId > 0)
            {
                stage = await _context.TournamentStages.FindAsync(stageId.Value);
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
                .Include(g => g.Members).ThenInclude(m => m.Entrant).ThenInclude(e => e.Members).ThenInclude(mem => mem.Athlete)
                .Where(g => g.StageId == stage.Id)
                .OrderBy(g => g.Name)
                .ToListAsync();

            Matches = await _context.Matches
                .Include(m => m.Player1).ThenInclude(p => p.Members).ThenInclude(mem => mem.Athlete)
                .Include(m => m.Player2).ThenInclude(p => p.Members).ThenInclude(mem => mem.Athlete)
                .Where(m => m.StageId == stage.Id)
                .ToListAsync();

            // Dynamic points calculation
            foreach (var group in Groups)
            {
                var groupMatches = Matches.Where(m => m.GroupId == group.Id).ToList();
                foreach (var member in group.Members)
                {
                    member.Points = groupMatches.Count(m => m.WinnerId == member.EntrantId && m.Status == MatchStatus.Confirmed);
                    member.GamesWon = groupMatches
                        .Where(m => m.Status == MatchStatus.Confirmed && (m.Player1Id == member.EntrantId || m.Player2Id == member.EntrantId))
                        .Sum(m => m.Player1Id == member.EntrantId ? m.Player1Score - m.Player2Score : m.Player2Score - m.Player1Score);
                }
                group.Members = group.Members
                    .OrderByDescending(m => m.Points)
                    .ThenByDescending(m => m.GamesWon)
                    .ToList();
            }

            return Page();
        }

        public async Task<IActionResult> OnPostGenerateGroupsAsync(int id, int stageId)
        {
            var stage = await _context.TournamentStages.FindAsync(stageId);
            if (stage == null) return NotFound();

            var entrants = await _context.TournamentEntrants
                .Where(e => e.TournamentId == id)
                .ToListAsync();

            // Clear old matches in this stage
            var oldMatches = await _context.Matches.Where(m => m.StageId == stageId).ToListAsync();
            _context.Matches.RemoveRange(oldMatches);

            // Clear old groups and their members
            var oldGroups = await _context.TournamentGroups.Where(g => g.StageId == stageId).ToListAsync();
            var groupIds = oldGroups.Select(g => g.Id).ToList();
            
            if (groupIds.Any())
            {
                var groupMembers = await _context.GroupMembers.Where(m => groupIds.Contains(m.GroupId)).ToListAsync();
                _context.GroupMembers.RemoveRange(groupMembers);
            }

            _context.TournamentGroups.RemoveRange(oldGroups);
            await _context.SaveChangesAsync();

            await _drawService.GenerateGroupsAsync(stageId, stage.GroupCount ?? 2, entrants);

            return RedirectToPage(new { id, stageId });
        }

        public async Task<IActionResult> OnPostGenerateMatchesAsync(int id, int stageId)
        {
            var oldMatches = await _context.Matches.Where(m => m.StageId == stageId).ToListAsync();
            _context.Matches.RemoveRange(oldMatches);
            await _context.SaveChangesAsync();

            await _drawService.GenerateRoundRobinMatchesAsync(stageId);

            return RedirectToPage(new { id, stageId });
        }

        public async Task<IActionResult> OnPostUpdateGroupsAsync(int id, int stageId, [FromForm] Dictionary<int, int> MemberGroups)
        {
            var stage = await _context.TournamentStages.FindAsync(stageId);
            if (stage == null) return NotFound();

            // Clear old matches in this stage since groups have changed
            var oldMatches = await _context.Matches.Where(m => m.StageId == stageId).ToListAsync();
            if (oldMatches.Any())
            {
                _context.Matches.RemoveRange(oldMatches);
            }

            var memberIds = MemberGroups.Keys.ToList();
            var members = await _context.GroupMembers.Where(m => memberIds.Contains(m.Id)).ToListAsync();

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
            var stage = await _context.TournamentStages.FindAsync(stageId);
            if (stage == null) return NotFound();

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

            var oldMatches = await _context.Matches.Where(m => m.StageId == knockoutStageId).ToListAsync();
            _context.Matches.RemoveRange(oldMatches);
            await _context.SaveChangesAsync();

            await _drawService.GenerateGroupToBracketAsync(stageId, knockoutStageId, stage.ParticipantsToAdvancePerGroup ?? 2, advanceFormat);

            return RedirectToPage("Bracket", new { id, stageId = knockoutStageId });
        }
    }
}

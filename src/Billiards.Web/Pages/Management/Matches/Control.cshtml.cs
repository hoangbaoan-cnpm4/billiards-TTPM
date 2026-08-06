using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Billiards.Web.Hubs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace Billiards.Web.Pages.Management.Matches
{
    [AllowAnonymous]
    public class ControlModel : PageModel
    {
        private readonly AppDbContext _context;
        private readonly IHubContext<LiveScoreHub> _hubContext;
        private readonly Billiards.Web.Services.IRatingService _ratingService;

        public ControlModel(AppDbContext context, IHubContext<LiveScoreHub> hubContext, Billiards.Web.Services.IRatingService ratingService)
        {
            _context = context;
            _hubContext = hubContext;
            _ratingService = ratingService;
        }

        public Match Match { get; set; } = null!;
        public Tournament Tournament { get; set; } = null!;
        public TournamentStage Stage { get; set; } = null!;

        public async Task<IActionResult> OnGetAsync(int id)
        {
            var match = await _context.Matches
                .Include(m => m.Player1).ThenInclude(p => p.Members).ThenInclude(mem => mem.Athlete)
                .Include(m => m.Player2).ThenInclude(p => p.Members).ThenInclude(mem => mem.Athlete)
                .Include(m => m.Tournament)
                .Include(m => m.Stage)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (match == null) return NotFound();

            Match = match;
            Tournament = match.Tournament;
            Stage = match.Stage;

            return Page();
        }

        public async Task<IActionResult> OnPostUpdateScoreAsync(int id, int p1, int p2, int version)
        {
            var match = await _context.Matches.FindAsync(id);
            if (match == null || match.Status >= MatchStatus.AwaitingConfirmation)
                return new JsonResult(new { success = false, message = "Trận đấu đã kết thúc hoặc không thể cập nhật." });

            if (match.Version != version)
            {
                return new JsonResult(new { success = false, message = "Tỉ số đã được cập nhật bởi thiết bị khác. Vui lòng tải lại trang.", reload = true });
            }

            if (match.Status == MatchStatus.Scheduled)
            {
                match.Status = MatchStatus.InProgress;
                match.StartedAtUtc = DateTime.UtcNow;
            }

            match.Player1Score += p1;
            match.Player2Score += p2;

            if (match.Player1Score < 0) match.Player1Score = 0;
            if (match.Player2Score < 0) match.Player2Score = 0;

            bool isMatchEnded = false;
            var stage = await _context.TournamentStages.FindAsync(match.StageId);
            if (stage != null && stage.Race > 0)
            {
                int race1 = match.Player1Handicap ?? stage.Race;
                int race2 = match.Player2Handicap ?? stage.Race;
                
                if (match.Player1Score >= race1 || match.Player2Score >= race2)
                {
                    match.Status = MatchStatus.AwaitingConfirmation;
                    match.CompletedAtUtc = DateTime.UtcNow;
                    match.WinnerId = match.Player1Score >= race1 ? match.Player1Id : match.Player2Id;
                    isMatchEnded = true;
                }
            }

            match.Version++;
            
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                return new JsonResult(new { success = false, message = "Trận đấu đang được cập nhật bởi trọng tài khác.", reload = true });
            }

            // Broadcast to SignalR
            if (isMatchEnded)
            {
                await _hubContext.Clients.Group($"Match_{id}").SendAsync("MatchEnded", match.Player1Score, match.Player2Score, match.WinnerId);
                await _hubContext.Clients.All.SendAsync("GlobalMatchEnded", id, match.Player1Score, match.Player2Score, match.WinnerId, (int)match.Status);
            }
            else
            {
                await _hubContext.Clients.Group($"Match_{id}").SendAsync("UpdateScore", match.Player1Score, match.Player2Score, (int)match.Status);
                await _hubContext.Clients.All.SendAsync("GlobalUpdateScore", id, match.Player1Score, match.Player2Score, (int)match.Status);
            }

            return new JsonResult(new { 
                success = true, 
                p1Score = match.Player1Score, 
                p2Score = match.Player2Score,
                status = match.Status.ToString(),
                isMatchEnded = isMatchEnded,
                newVersion = match.Version
            });
        }

        public async Task<IActionResult> OnPostUpdateStatsAsync(int id, int p1Br, int p2Br, int p1To, int p2To, int version)
        {
            var match = await _context.Matches.FindAsync(id);
            if (match == null || match.Status >= MatchStatus.AwaitingConfirmation)
                return new JsonResult(new { success = false, message = "Trận đấu đã kết thúc hoặc không thể cập nhật." });

            if (match.Version != version)
                return new JsonResult(new { success = false, message = "Dữ liệu đã thay đổi. Vui lòng tải lại trang.", reload = true });

            match.Player1BreakAndRun += p1Br;
            match.Player2BreakAndRun += p2Br;
            
            match.Player1Timeouts += p1To;
            match.Player2Timeouts += p2To;
            
            if (match.Player1BreakAndRun < 0) match.Player1BreakAndRun = 0;
            if (match.Player2BreakAndRun < 0) match.Player2BreakAndRun = 0;
            if (match.Player1Timeouts < 0) match.Player1Timeouts = 0;
            if (match.Player2Timeouts < 0) match.Player2Timeouts = 0;

            match.Version++;
            
            try { await _context.SaveChangesAsync(); }
            catch (DbUpdateConcurrencyException) { return new JsonResult(new { success = false, message = "Lỗi đồng bộ.", reload = true }); }

            await _hubContext.Clients.Group($"Match_{id}").SendAsync("UpdateStats", match.Player1BreakAndRun, match.Player2BreakAndRun, match.Player1Timeouts, match.Player2Timeouts);

            return new JsonResult(new { 
                success = true, 
                p1Br = match.Player1BreakAndRun, 
                p2Br = match.Player2BreakAndRun,
                p1To = match.Player1Timeouts,
                p2To = match.Player2Timeouts,
                newVersion = match.Version
            });
        }

        public async Task<IActionResult> OnPostUpdateTableNameAsync(int id, string tableName, int version)
        {
            var match = await _context.Matches.FindAsync(id);
            if (match == null || match.Status >= MatchStatus.AwaitingConfirmation)
                return new JsonResult(new { success = false, message = "Trận đấu đã kết thúc." });

            if (match.Version != version)
                return new JsonResult(new { success = false, message = "Dữ liệu đã thay đổi. Vui lòng tải lại trang.", reload = true });

            match.TableName = tableName;
            match.Version++;
            
            try { await _context.SaveChangesAsync(); }
            catch (DbUpdateConcurrencyException) { return new JsonResult(new { success = false, message = "Lỗi đồng bộ.", reload = true }); }

            await _hubContext.Clients.Group($"Match_{id}").SendAsync("UpdateTable", match.TableName);
            await _hubContext.Clients.All.SendAsync("GlobalUpdateTable", id, match.TableName);

            return new JsonResult(new { success = true, tableName = match.TableName, newVersion = match.Version });
        }

        public async Task<IActionResult> OnPostEndMatchAsync(int id, int version)
        {
            var match = await _context.Matches.FindAsync(id);
            if (match == null) return BadRequest();

            if (match.Version != version)
            {
                TempData["ErrorMessage"] = "Trận đấu đã thay đổi. Vui lòng tải lại trang.";
                return RedirectToPage(new { id });
            }

            match.Status = MatchStatus.AwaitingConfirmation;
            match.CompletedAtUtc = DateTime.UtcNow;

            // Determine winner based on score
            if (match.Player1Score > match.Player2Score)
                match.WinnerId = match.Player1Id;
            else if (match.Player2Score > match.Player1Score)
                match.WinnerId = match.Player2Id;
            else
                match.WinnerId = match.Player1Id; // Tie breaker not implemented

            match.Version++;
            
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                TempData["ErrorMessage"] = "Trận đấu đang được cập nhật bởi trọng tài khác. Vui lòng chờ giây lát và tải lại trang.";
                return RedirectToPage(new { id });
            }
            
            await _hubContext.Clients.Group($"Match_{id}").SendAsync("MatchEnded", match.Player1Score, match.Player2Score, match.WinnerId);
            await _hubContext.Clients.All.SendAsync("GlobalMatchEnded", id, match.Player1Score, match.Player2Score, match.WinnerId, (int)match.Status);

            return RedirectToPage(new { id });
        }

        public async Task<IActionResult> OnPostConfirmMatchAsync(int id, int version)
        {
            var match = await _context.Matches.FindAsync(id);
            if (match == null || match.Status != MatchStatus.AwaitingConfirmation) return BadRequest();

            if (match.Version != version)
            {
                TempData["ErrorMessage"] = "Trận đấu đã thay đổi. Vui lòng kiểm tra lại.";
                return RedirectToPage(new { id });
            }

            match.Status = MatchStatus.Confirmed;
            await AdvanceWinnerAsync(match);
            
            match.Version++;
            
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                TempData["ErrorMessage"] = "Trận đấu đang được cập nhật bởi trọng tài khác. Vui lòng chờ giây lát và tải lại trang.";
                return RedirectToPage(new { id });
            }

            await _ratingService.CalculateAndApplyRatingAsync(id);

            return RedirectToPage(new { id });
        }

        public async Task<IActionResult> OnPostWalkoverAsync(int id, int winnerEntrantId, int version)
        {
            var match = await _context.Matches.FindAsync(id);
            if (match == null) return BadRequest();

            if (match.Version != version)
            {
                TempData["ErrorMessage"] = "Dữ liệu đã thay đổi. Vui lòng tải lại trang.";
                return RedirectToPage(new { id });
            }

            match.Status = MatchStatus.Walkover;
            match.CompletedAtUtc = DateTime.UtcNow;
            match.WinnerId = winnerEntrantId;

            await AdvanceWinnerAsync(match);
            
            match.Version++;
            
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                TempData["ErrorMessage"] = "Trận đấu đang được cập nhật bởi trọng tài khác. Vui lòng chờ giây lát và tải lại trang.";
                return RedirectToPage(new { id });
            }

            await _hubContext.Clients.Group($"Match_{id}").SendAsync("MatchEnded", match.Player1Score, match.Player2Score, match.WinnerId);
            await _hubContext.Clients.All.SendAsync("GlobalMatchEnded", id, match.Player1Score, match.Player2Score, match.WinnerId, (int)match.Status);

            return RedirectToPage(new { id });
        }

        private async Task AdvanceWinnerAsync(Match match)
        {
            if (match.WinnerId == null) return;
            
            // Special case for Grand Final Reset in Double Elimination
            if (match.BracketNode == "GF-1" && match.WinnerId == match.Player1Id)
            {
                // Winner of WB won GF-1. The tournament is over! Cancel GF-2.
                if (match.NextMatchId.HasValue)
                {
                    var gf2 = await _context.Matches.FindAsync(match.NextMatchId.Value);
                    if (gf2 != null && gf2.BracketNode == "GF-2")
                    {
                        gf2.Status = MatchStatus.Cancelled;
                        gf2.Player1Id = null;
                        gf2.Player2Id = null;
                    }
                }
                return; // Do not advance anyone to GF-2
            }

            // 1. Advance Winner
            if (match.NextMatchId.HasValue)
            {
                var nextMatch = await _context.Matches.FindAsync(match.NextMatchId.Value);
                if (nextMatch != null)
                {
                    if (match.IsNextMatchPlayer1) nextMatch.Player1Id = match.WinnerId;
                    else nextMatch.Player2Id = match.WinnerId;
                }
            }

            // 2. Advance Loser (for Double Elimination)
            int? loserId = match.WinnerId == match.Player1Id ? match.Player2Id : match.Player1Id;
            if (loserId.HasValue && match.NextLoserMatchId.HasValue)
            {
                var nextLoserMatch = await _context.Matches.FindAsync(match.NextLoserMatchId.Value);
                if (nextLoserMatch != null)
                {
                    if (match.IsNextLoserMatchPlayer1) nextLoserMatch.Player1Id = loserId;
                    else nextLoserMatch.Player2Id = loserId;
                }
            }
        }

        public async Task<IActionResult> OnPostReopenMatchAsync(int id, int version)
        {
            var match = await _context.Matches.FindAsync(id);
            if (match == null || match.Status < MatchStatus.Confirmed) return BadRequest();

            if (match.Version != version)
            {
                TempData["ErrorMessage"] = "Trận đấu đã thay đổi. Vui lòng tải lại trang.";
                return RedirectToPage(new { id });
            }

            // Check if next matches have started
            if (match.NextMatchId.HasValue)
            {
                var nextMatch = await _context.Matches.FindAsync(match.NextMatchId.Value);
                if (nextMatch != null && nextMatch.Status > MatchStatus.Scheduled && nextMatch.Status != MatchStatus.Cancelled)
                {
                    TempData["ErrorMessage"] = "Không thể mở lại vì trận đấu tiếp theo của VĐV thắng đã bắt đầu.";
                    return RedirectToPage(new { id });
                }
            }

            int? loserId = match.WinnerId == match.Player1Id ? match.Player2Id : match.Player1Id;
            if (loserId.HasValue && match.NextLoserMatchId.HasValue)
            {
                var nextLoserMatch = await _context.Matches.FindAsync(match.NextLoserMatchId.Value);
                if (nextLoserMatch != null && nextLoserMatch.Status > MatchStatus.Scheduled && nextLoserMatch.Status != MatchStatus.Cancelled)
                {
                    TempData["ErrorMessage"] = "Không thể mở lại vì trận đấu nhánh thua của VĐV thua đã bắt đầu.";
                    return RedirectToPage(new { id });
                }
            }

            // 1. Revert rating
            await _ratingService.RevertRatingAsync(id);

            // 2. Undo advance
            await UndoAdvanceWinnerAsync(match);

            // 3. Reset match status
            match.Status = MatchStatus.InProgress;
            match.WinnerId = null;
            match.CompletedAtUtc = null;
            match.Version++;

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                TempData["ErrorMessage"] = "Lỗi đồng bộ. Vui lòng tải lại trang.";
                return RedirectToPage(new { id });
            }

            await _hubContext.Clients.Group($"Match_{id}").SendAsync("UpdateScore", match.Player1Score, match.Player2Score, (int)match.Status);
            await _hubContext.Clients.All.SendAsync("GlobalUpdateScore", id, match.Player1Score, match.Player2Score, (int)match.Status);

            return RedirectToPage(new { id });
        }

        private async Task UndoAdvanceWinnerAsync(Match match)
        {
            if (match.WinnerId == null) return;
            
            if (match.BracketNode == "GF-1" && match.WinnerId == match.Player1Id)
            {
                if (match.NextMatchId.HasValue)
                {
                    var gf2 = await _context.Matches.FindAsync(match.NextMatchId.Value);
                    if (gf2 != null && gf2.BracketNode == "GF-2")
                    {
                        gf2.Status = MatchStatus.Scheduled;
                    }
                }
            }

            if (match.NextMatchId.HasValue)
            {
                var nextMatch = await _context.Matches.FindAsync(match.NextMatchId.Value);
                if (nextMatch != null)
                {
                    if (match.IsNextMatchPlayer1 && nextMatch.Player1Id == match.WinnerId) nextMatch.Player1Id = null;
                    else if (!match.IsNextMatchPlayer1 && nextMatch.Player2Id == match.WinnerId) nextMatch.Player2Id = null;
                }
            }

            int? loserId = match.WinnerId == match.Player1Id ? match.Player2Id : match.Player1Id;
            if (loserId.HasValue && match.NextLoserMatchId.HasValue)
            {
                var nextLoserMatch = await _context.Matches.FindAsync(match.NextLoserMatchId.Value);
                if (nextLoserMatch != null)
                {
                    if (match.IsNextLoserMatchPlayer1 && nextLoserMatch.Player1Id == loserId) nextLoserMatch.Player1Id = null;
                    else if (!match.IsNextLoserMatchPlayer1 && nextLoserMatch.Player2Id == loserId) nextLoserMatch.Player2Id = null;
                }
            }
        }
    }
}

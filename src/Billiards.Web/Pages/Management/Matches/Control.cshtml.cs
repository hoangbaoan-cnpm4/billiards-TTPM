using System;
using System.Linq;
using System.Threading.Tasks;
using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Billiards.Web.Hubs;
using Billiards.Web.Security;
using Billiards.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace Billiards.Web.Pages.Management.Matches;

[Authorize]
public class ControlModel : PageModel
{
    private readonly AppDbContext _context;
    private readonly IHubContext<LiveScoreHub> _hubContext;
    private readonly IMatchControlService _matchControlService;
    private readonly IMatchRulesSnapshotService _rulesSnapshotService;

    public ControlModel(
        AppDbContext context,
        IHubContext<LiveScoreHub> hubContext,
        IMatchControlService matchControlService,
        IMatchRulesSnapshotService rulesSnapshotService)
    {
        _context = context;
        _hubContext = hubContext;
        _matchControlService = matchControlService;
        _rulesSnapshotService = rulesSnapshotService;
    }

    public Match Match { get; set; } = null!;
    public Tournament Tournament { get; set; } = null!;
    public TournamentStage Stage { get; set; } = null!;
    public int? NextBreakerEntrantId { get; set; }

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var match = await _context.Matches
            .Include(m => m.Player1!).ThenInclude(p => p.Members).ThenInclude(member => member.Athlete)
            .Include(m => m.Player2!).ThenInclude(p => p.Members).ThenInclude(member => member.Athlete)
            .Include(m => m.Tournament)
            .Include(m => m.Stage)
            .Include(m => m.Racks)
            .FirstOrDefaultAsync(m => m.Id == id);

        if (match is null)
        {
            return NotFound();
        }

        Match = match;
        Tournament = match.Tournament;
        Stage = match.Stage;
        NextBreakerEntrantId = DetermineNextBreaker(match);

        if (match.Status == MatchStatus.Scheduled &&
            match.Player1Id.HasValue &&
            match.Player2Id.HasValue)
        {
            try
            {
                match.HandicapSnapshotApplied = false;
                await _rulesSnapshotService.ApplyAsync([match], match.Stage);
            }
            catch (InvalidOperationException)
            {
                // Keep the stored snapshot if the current matrix cannot be applied yet.
            }
        }

        return Page();
    }

    public async Task<IActionResult> OnPostStartMatchAsync(int id, int version)
    {
        var result = await _matchControlService.StartAsync(id, version);
        if (!result.Success)
        {
            TempData["ErrorMessage"] = result.ErrorMessage;
            return RedirectToPage(new { id });
        }

        var match = result.Match!;
        await BroadcastScoreAsync(match);
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostRecordRackAsync(
        int id,
        int winnerEntrantId,
        int version,
        int? firstBreakerEntrantId)
    {
        var result = await _matchControlService.RecordRackAsync(id, winnerEntrantId, version, firstBreakerEntrantId);
        if (!result.Success)
        {
            var error = new { success = false, message = result.ErrorMessage, reload = result.RequiresReload };
            return result.IsConcurrencyConflict
                ? StatusCode(StatusCodes.Status409Conflict, error)
                : new JsonResult(error);
        }

        var match = result.Match!;
        var recordedRack = match.Racks.OrderByDescending(rack => rack.Sequence).First();
        if (result.MatchEnded)
        {
            await BroadcastMatchEndedAsync(match);
        }
        else
        {
            await BroadcastScoreAsync(match);
        }

        return new JsonResult(new
        {
            success = true,
            p1Score = match.Player1Score,
            p2Score = match.Player2Score,
            p1Actual = match.Player1ActualRacks,
            p2Actual = match.Player2ActualRacks,
            status = match.Status.ToString(),
            isMatchEnded = result.MatchEnded,
            rack = new
            {
                recordedRack.Sequence,
                recordedRack.WinnerEntrantId,
                recordedRack.BreakerEntrantId
            },
            nextBreakerEntrantId = DetermineNextBreaker(match),
            newVersion = match.Version
        });
    }

    public async Task<IActionResult> OnPostUndoLastRackAsync(int id, string reason, int version)
    {
        var result = await _matchControlService.UndoLastRackAsync(id, reason, version);
        if (!result.Success)
        {
            var error = new { success = false, message = result.ErrorMessage, reload = result.RequiresReload };
            return result.IsConcurrencyConflict
                ? StatusCode(StatusCodes.Status409Conflict, error)
                : new JsonResult(error);
        }

        var match = result.Match!;
        await BroadcastScoreAsync(match);
        return new JsonResult(new
        {
            success = true,
            p1Score = match.Player1Score,
            p2Score = match.Player2Score,
            p1Actual = match.Player1ActualRacks,
            p2Actual = match.Player2ActualRacks,
            status = match.Status.ToString(),
            nextBreakerEntrantId = DetermineNextBreaker(match),
            newVersion = match.Version
        });
    }

    public async Task<IActionResult> OnPostUpdateStatsAsync(int id, int p1Br, int p2Br, int p1To, int p2To, int version)
    {
        var result = await _matchControlService.UpdateStatsAsync(id, p1Br, p2Br, p1To, p2To, version);
        if (!result.Success)
        {
            var error = new { success = false, message = result.ErrorMessage, reload = result.RequiresReload };
            return result.IsConcurrencyConflict
                ? StatusCode(StatusCodes.Status409Conflict, error)
                : new JsonResult(error);
        }

        var match = result.Match!;
        await _hubContext.Clients.Group($"Match_{id}").SendAsync("UpdateStats", match.Player1BreakAndRun, match.Player2BreakAndRun, match.Player1Timeouts, match.Player2Timeouts);
        return new JsonResult(new
        {
            success = true,
            p1Br = match.Player1BreakAndRun,
            p2Br = match.Player2BreakAndRun,
            p1To = match.Player1Timeouts,
            p2To = match.Player2Timeouts,
            newVersion = match.Version
        });
    }

    public async Task<IActionResult> OnPostUpdateTableNameAsync(int id, string? tableName, int version)
    {
        var result = await _matchControlService.UpdateTableNameAsync(id, tableName, version);
        if (!result.Success)
        {
            var error = new { success = false, message = result.ErrorMessage, reload = result.RequiresReload };
            return result.IsConcurrencyConflict
                ? StatusCode(StatusCodes.Status409Conflict, error)
                : new JsonResult(error);
        }

        var match = result.Match!;
        await _hubContext.Clients.Group($"Match_{id}").SendAsync("UpdateTable", match.TableName);
        await _hubContext.Clients.All.SendAsync("GlobalUpdateTable", id, match.TableName);
        return new JsonResult(new { success = true, tableName = match.TableName, newVersion = match.Version });
    }

    public async Task<IActionResult> OnPostEndMatchAsync(int id, int version)
    {
        var result = await _matchControlService.EndAsync(id, version);
        if (!result.Success)
        {
            TempData["ErrorMessage"] = result.ErrorMessage;
            return RedirectToPage(new { id });
        }

        await BroadcastMatchEndedAsync(result.Match!);
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostConfirmMatchAsync(int id, int version)
    {
        var result = await _matchControlService.ConfirmAsync(id, version);
        if (!result.Success)
        {
            if (result.IsConcurrencyConflict)
            {
                return StatusCode(StatusCodes.Status409Conflict, new
                {
                    success = false,
                    message = result.ErrorMessage,
                    reload = result.RequiresReload
                });
            }

            TempData["ErrorMessage"] = result.ErrorMessage;
        }

        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostWalkoverAsync(int id, int winnerEntrantId, int version)
    {
        var result = await _matchControlService.WalkoverAsync(id, winnerEntrantId, version);
        if (!result.Success)
        {
            TempData["ErrorMessage"] = result.ErrorMessage;
            return RedirectToPage(new { id });
        }

        await BroadcastMatchEndedAsync(result.Match!);
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostReopenMatchAsync(int id, string reason, int version)
    {
        if (!User.IsInRole(AppRoles.Admin))
        {
            return Forbid();
        }

        var result = await _matchControlService.ReopenAsync(id, reason, version);
        if (!result.Success)
        {
            var error = new { success = false, message = result.ErrorMessage, reload = result.RequiresReload };
            return result.IsConcurrencyConflict
                ? StatusCode(StatusCodes.Status409Conflict, error)
                : BadRequest(error);
        }

        var match = result.Match!;
        await BroadcastScoreAsync(match);
        return new JsonResult(new { success = true, newVersion = match.Version });
    }

    private Task BroadcastScoreAsync(Match match) => Task.WhenAll(
        _hubContext.Clients.Group($"Match_{match.Id}").SendAsync("UpdateScore", match.Player1Score, match.Player2Score, (int)match.Status),
        _hubContext.Clients.All.SendAsync("GlobalUpdateScore", match.Id, match.Player1Score, match.Player2Score, (int)match.Status));

    private Task BroadcastMatchEndedAsync(Match match) => Task.WhenAll(
        _hubContext.Clients.Group($"Match_{match.Id}").SendAsync("MatchEnded", match.Player1Score, match.Player2Score, match.WinnerId),
        _hubContext.Clients.All.SendAsync("GlobalMatchEnded", match.Id, match.Player1Score, match.Player2Score, match.WinnerId, (int)match.Status));

    private static int? DetermineNextBreaker(Match match)
    {
        var previousRack = match.Racks
            .Where(rack => !rack.IsVoided)
            .OrderByDescending(rack => rack.Sequence)
            .FirstOrDefault();
        if (previousRack is null)
        {
            return null;
        }

        return match.BreakRule switch
        {
            BreakRule.WinnerBreaks => previousRack.WinnerEntrantId,
            BreakRule.LoserBreaks => previousRack.WinnerEntrantId == match.Player1Id ? match.Player2Id : match.Player1Id,
            BreakRule.AlternateBreaks => previousRack.BreakerEntrantId == match.Player1Id ? match.Player2Id : match.Player1Id,
            _ => match.Player1Id
        };
    }
}

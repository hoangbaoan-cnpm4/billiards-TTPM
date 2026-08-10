using System.Text.Json;
using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Billiards.Web.Services;

public sealed class RegistrationService : IRegistrationService
{
    private readonly AppDbContext _context;
    private readonly INameNormalizationService _nameNormalization;

    public RegistrationService(AppDbContext context, INameNormalizationService nameNormalization)
    {
        _context = context;
        _nameNormalization = nameNormalization;
    }

    public async Task<RegistrationCommandResult> ApproveAsync(
        int tournamentId,
        long requestId,
        string? reviewerUserId)
    {
        var request = await _context.RegistrationRequests
            .Include(item => item.Tournament)
            .SingleOrDefaultAsync(item => item.Id == requestId && item.TournamentId == tournamentId);

        if (request is null)
        {
            return RegistrationCommandResult.Failure("Không tìm thấy yêu cầu đăng ký trong giải đấu này.");
        }

        if (request.Status != RegistrationRequestStatus.Pending)
        {
            return RegistrationCommandResult.Failure("Yêu cầu đăng ký không còn ở trạng thái chờ duyệt.");
        }

        if (request.Tournament.Format == TournamentFormat.Team)
        {
            return RegistrationCommandResult.Failure("Production V1 không hỗ trợ đăng ký thể thức đồng đội.");
        }

        IDbContextTransaction? transaction = null;
        try
        {
            if (_context.Database.IsRelational())
            {
                transaction = await _context.Database.BeginTransactionAsync();
            }

            if (request.Tournament.MaxParticipants is int maximum)
            {
                var approvedCount = await _context.RegistrationRequests.CountAsync(item =>
                    item.TournamentId == tournamentId && item.Status == RegistrationRequestStatus.Approved);
                if (approvedCount >= maximum)
                {
                    await RollbackAsync(transaction);
                    return RegistrationCommandResult.Failure($"Giải đấu đã đạt giới hạn {maximum} người đăng ký.");
                }
            }

            var athleteResult = await ResolveAthleteAsync(request);
            if (!athleteResult.Success || athleteResult.Athlete is null)
            {
                await RollbackAsync(transaction);
                return RegistrationCommandResult.Failure(athleteResult.ErrorMessage!);
            }

            var athlete = athleteResult.Athlete;
            var alreadyEntered = await _context.TournamentEntrantMembers.AnyAsync(member =>
                member.AthleteId == athlete.Id && member.TournamentEntrant.TournamentId == tournamentId);
            if (alreadyEntered)
            {
                await RollbackAsync(transaction);
                return RegistrationCommandResult.Failure("Vận động viên này đã có trong danh sách thi đấu của giải.");
            }

            var entrant = new TournamentEntrant
            {
                TournamentId = tournamentId,
                RatingSnapshot = athlete.GlobalRating,
                RatedMatchCountSnapshot = athlete.RatedMatchCount
            };
            entrant.Members.Add(new TournamentEntrantMember { Athlete = athlete, AthleteId = athlete.Id });

            request.ExistingAthleteId = athlete.Id;
            request.Athlete = athlete;
            request.AthleteId = athlete.Id;
            request.Entrant = entrant;
            request.Status = RegistrationRequestStatus.Approved;
            request.ReviewedByUserId = reviewerUserId;
            request.ReviewedAtUtc = DateTime.UtcNow;

            _context.TournamentEntrants.Add(entrant);
            _context.AuditLogs.Add(new AuditLog
            {
                UserId = reviewerUserId,
                Action = "REGISTRATION_APPROVED",
                EntityType = nameof(RegistrationRequest),
                EntityId = request.Id.ToString(),
                NewValuesJson = JsonSerializer.Serialize(new
                {
                    request.TournamentId,
                    AthleteId = athlete.Id,
                    AthleteName = athlete.DisplayName
                }),
                CreatedAtUtc = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
            if (transaction is not null) await transaction.CommitAsync();
            return RegistrationCommandResult.Ok();
        }
        catch (DbUpdateConcurrencyException)
        {
            await RollbackAsync(transaction);
            return RegistrationCommandResult.Failure("Yêu cầu đã được người khác xử lý. Hãy tải lại trang.");
        }
        catch (DbUpdateException)
        {
            await RollbackAsync(transaction);
            return RegistrationCommandResult.Failure("Không thể duyệt vì dữ liệu đăng ký hoặc entrant bị trùng.");
        }
        catch
        {
            await RollbackAsync(transaction);
            throw;
        }
        finally
        {
            if (transaction is not null) await transaction.DisposeAsync();
        }
    }

    public async Task<RegistrationCommandResult> UndoApprovalAsync(
        int tournamentId,
        long requestId,
        string? reviewerUserId)
    {
        var request = await _context.RegistrationRequests
            .Include(item => item.Entrant!)
                .ThenInclude(entrant => entrant.Members)
            .SingleOrDefaultAsync(item => item.Id == requestId && item.TournamentId == tournamentId);

        if (request is null || request.Status != RegistrationRequestStatus.Approved || request.Entrant is null)
        {
            return RegistrationCommandResult.Failure("Yêu cầu không còn là đăng ký đã duyệt hợp lệ.");
        }

        var entrant = request.Entrant;
        var linkedRequestCount = await _context.RegistrationRequests.CountAsync(item => item.EntrantId == entrant.Id);
        if (entrant.Members.Count != 1 || linkedRequestCount != 1)
        {
            return RegistrationCommandResult.Failure("Không thể hoàn tác sau khi entrant đã được ghép đôi. Hãy hủy ghép đôi trước.");
        }

        var isUsed = await _context.Matches.AnyAsync(match =>
                match.Player1Id == entrant.Id || match.Player2Id == entrant.Id || match.WinnerId == entrant.Id) ||
            await _context.GroupMembers.AnyAsync(member => member.EntrantId == entrant.Id);
        if (isUsed)
        {
            return RegistrationCommandResult.Failure("Không thể hoàn tác vì entrant đã được sử dụng trong bảng hoặc trận đấu.");
        }

        IDbContextTransaction? transaction = null;
        try
        {
            if (_context.Database.IsRelational())
            {
                transaction = await _context.Database.BeginTransactionAsync();
            }

            _context.TournamentEntrants.Remove(entrant);
            request.Status = RegistrationRequestStatus.Pending;
            request.AthleteId = null;
            request.Athlete = null;
            request.EntrantId = null;
            request.Entrant = null;
            request.ReviewedByUserId = null;
            request.ReviewedAtUtc = null;

            _context.AuditLogs.Add(new AuditLog
            {
                UserId = reviewerUserId,
                Action = "REGISTRATION_APPROVAL_UNDONE",
                EntityType = nameof(RegistrationRequest),
                EntityId = request.Id.ToString(),
                OldValuesJson = JsonSerializer.Serialize(new { EntrantId = entrant.Id }),
                CreatedAtUtc = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
            if (transaction is not null) await transaction.CommitAsync();
            return RegistrationCommandResult.Ok();
        }
        catch (DbUpdateConcurrencyException)
        {
            await RollbackAsync(transaction);
            return RegistrationCommandResult.Failure("Yêu cầu đã được người khác xử lý. Hãy tải lại trang.");
        }
        catch
        {
            await RollbackAsync(transaction);
            throw;
        }
        finally
        {
            if (transaction is not null) await transaction.DisposeAsync();
        }
    }

    private async Task<AthleteResolution> ResolveAthleteAsync(RegistrationRequest request)
    {
        if (request.ExistingAthleteId is not Guid athleteId)
        {
            var normalizedName = _nameNormalization.NormalizeName(request.PlayerName);
            var athlete = new Athlete
            {
                DisplayName = request.PlayerName.Trim(),
                NormalizedName = normalizedName,
                SearchName = _nameNormalization.CreateSearchName(normalizedName),
                InternalNameKey = Guid.NewGuid().ToString("N")
            };
            _context.Athletes.Add(athlete);
            return AthleteResolution.Ok(athlete);
        }

        var existing = await _context.Athletes.FindAsync(athleteId);
        if (existing is null)
        {
            return AthleteResolution.Failure("Vận động viên được chọn không còn tồn tại.");
        }

        var visited = new HashSet<Guid>();
        while (existing.IsMerged && existing.MergedTargetId is Guid targetId)
        {
            if (!visited.Add(existing.Id))
            {
                return AthleteResolution.Failure("Chuỗi hợp nhất vận động viên không hợp lệ.");
            }

            var target = await _context.Athletes.FindAsync(targetId);
            if (target is null)
            {
                return AthleteResolution.Failure("Không tìm thấy vận động viên đích sau khi hợp nhất.");
            }
            existing = target;
        }

        if (!existing.IsActive)
        {
            return AthleteResolution.Failure("Vận động viên đã ngừng hoạt động.");
        }

        return AthleteResolution.Ok(existing);
    }

    private static async Task RollbackAsync(IDbContextTransaction? transaction)
    {
        if (transaction is not null) await transaction.RollbackAsync();
    }

    private sealed record AthleteResolution(bool Success, Athlete? Athlete, string? ErrorMessage)
    {
        public static AthleteResolution Ok(Athlete athlete) => new(true, athlete, null);
        public static AthleteResolution Failure(string message) => new(false, null, message);
    }
}

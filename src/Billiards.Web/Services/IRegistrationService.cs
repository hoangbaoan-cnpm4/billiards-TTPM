namespace Billiards.Web.Services;

public interface IRegistrationService
{
    Task<RegistrationCommandResult> ApproveAsync(int tournamentId, long requestId, string? reviewerUserId);
    Task<RegistrationCommandResult> UndoApprovalAsync(int tournamentId, long requestId, string? reviewerUserId);
}

public sealed record RegistrationCommandResult(bool Success, string? ErrorMessage = null)
{
    public static RegistrationCommandResult Ok() => new(true);
    public static RegistrationCommandResult Failure(string message) => new(false, message);
}

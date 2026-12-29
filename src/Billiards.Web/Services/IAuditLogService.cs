using System.Threading.Tasks;

namespace Billiards.Web.Services
{
    public interface IAuditLogService
    {
        Task LogAsync(string action, string entityName, string entityId, string details, string? username = null);
    }
}

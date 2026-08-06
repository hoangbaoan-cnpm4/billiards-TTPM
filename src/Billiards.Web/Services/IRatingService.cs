using System.Threading.Tasks;

namespace Billiards.Web.Services
{
    public interface IRatingService
    {
        Task CalculateAndApplyRatingAsync(int matchId);
        Task RevertRatingAsync(int matchId);
    }
}

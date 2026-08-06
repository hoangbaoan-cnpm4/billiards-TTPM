using Microsoft.AspNetCore.SignalR;
using System.Threading.Tasks;

namespace Billiards.Web.Hubs
{
    public class LiveScoreHub : Hub
    {
        public async Task JoinMatchGroup(int matchId)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"Match_{matchId}");
        }

        public async Task LeaveMatchGroup(int matchId)
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"Match_{matchId}");
        }
    }
}

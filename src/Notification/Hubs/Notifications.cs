using Microsoft.AspNetCore.SignalR;

namespace NotificationService.Hubs;

public class NotificationHub : Hub
{
    // Rider joins their group with the same RiderId carried by ride events.
    public async Task RegisterUser(string userId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, userId);
    }

    public async Task UnregisterUser(string userId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, userId);
    }

    // Driver clients join the group that receives new-trip broadcasts.
    public async Task RegisterDriver()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, "All_Drivers");
    }

    public async Task UnregisterDriver()
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, "All_Drivers");
    }
}
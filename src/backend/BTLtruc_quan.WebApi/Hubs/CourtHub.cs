using BTLtruc_quan.Shared.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace BTLtruc_quan.WebApi.Hubs;

public interface ICourtHubClient
{
    Task CourtSlotReleased(SlotStateChangedMessage message);
    Task CourtSlotLocked(SlotStateChangedMessage message);
    Task CourtSlotUpdated(SlotStateChangedMessage message);
    Task CourtStatusChanged(CourtTimeSlotCellDto cell);
    Task CourtCellUpdated(int courtId, int timeSlotId, string status, string? bookingCode, string? customerName);
}

[Authorize]
public class CourtHub : Hub<ICourtHubClient>
{
    public async Task JoinBranchGroup(long branchId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"branch_{branchId}");
    }

    public async Task LeaveBranchGroup(long branchId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"branch_{branchId}");
    }
}

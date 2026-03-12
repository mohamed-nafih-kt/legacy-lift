using Microsoft.AspNetCore.SignalR;

namespace LegacyLift.API.Hubs;

/// <summary>
/// SignalR hub for real-time modernization updates.
/// Clients join a group named by their jobId to receive live agent logs and status updates.
/// </summary>
public class ModernizationHub : Hub
{
    // Simple job-ID validation to prevent group-name abuse.
    // Production would verify the caller owns the job.
    private static bool IsValidJobId(string jobId) =>
        !string.IsNullOrWhiteSpace(jobId) && jobId.Length == 32 && jobId.All(char.IsAsciiHexDigitLower);

    /// <summary>
    /// Client calls this to subscribe to updates for a specific job.
    /// </summary>
    public async Task JoinJob(string jobId)
    {
        if (!IsValidJobId(jobId))
        {
            await Clients.Caller.SendAsync("Error", "Invalid job ID format");
            return;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, jobId);
        await Clients.Caller.SendAsync("Joined", jobId);
    }

    /// <summary>
    /// Client calls this to unsubscribe from a job's updates.
    /// </summary>
    public async Task LeaveJob(string jobId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, jobId);
    }
}

using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Parko.Services;

namespace Parko.Hubs;

/// <summary>
/// Support chat between registered users and administrators. Only authenticated users can connect.
/// A user writes to all administrators; an administrator answers a specific user.
/// </summary>
[Authorize]
public class ChatHub : Hub
{
    public const string AdminsGroup = "admins";
    private static readonly TimeSpan OfflineGracePeriod = TimeSpan.FromSeconds(8);

    private readonly ChatStore _store;
    private readonly IHubContext<ChatHub> _hubContext;

    public ChatHub(ChatStore store, IHubContext<ChatHub> hubContext)
    {
        _store = store;
        _hubContext = hubContext;
    }

    private static string UserGroup(string userId) => $"user-{userId}";

    private bool IsAdministrator => Context.User?.IsInRole(IdentitySeeder.AdministratorRole) == true;

    private string UserId => Context.User?.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new HubException("You must be logged in.");

    private string UserName => Context.User?.Identity?.Name ?? "User";

    public override async Task OnConnectedAsync()
    {
        var userId = UserId;
        await Groups.AddToGroupAsync(Context.ConnectionId, UserGroup(userId));

        if (IsAdministrator)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, AdminsGroup);
            await Clients.Caller.SendAsync("Conversations", _store.GetConversations());
        }
        else
        {
            var firstConnection = _store.UserConnected(userId, UserName);
            await Clients.Caller.SendAsync("History", _store.GetMessages(userId));
            if (firstConnection)
            {
                await Clients.Group(AdminsGroup).SendAsync("UserJoined", new
                {
                    userId,
                    userName = UserName,
                    atUtc = DateTime.UtcNow
                });
            }
        }

        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (!IsAdministrator && _store.UserDisconnected(UserId))
        {
            var userId = UserId;
            // Every page load reconnects the hub, so wait before telling administrators the user left.
            _ = Task.Run(async () =>
            {
                await Task.Delay(OfflineGracePeriod);
                if (_store.TryMarkOffline(userId))
                {
                    await _hubContext.Clients.Group(AdminsGroup).SendAsync("UserLeft", userId);
                }
            });
        }

        await base.OnDisconnectedAsync(exception);
    }

    /// <summary>A registered user writes to the administrators.</summary>
    public async Task SendToAdmins(string text)
    {
        if (IsAdministrator)
        {
            throw new HubException("Administrators reply to a specific user.");
        }

        var cleaned = CleanText(text);
        var userId = UserId;
        var message = _store.Add(userId, UserName, fromAdmin: false, cleaned);
        await Clients.Group(UserGroup(userId)).SendAsync("ReceiveMessage", message);
        await Clients.Group(AdminsGroup).SendAsync("ReceiveMessage", message);
    }

    /// <summary>An administrator answers a user.</summary>
    [Authorize(Roles = IdentitySeeder.AdministratorRole)]
    public async Task SendToUser(string userId, string text)
    {
        var cleaned = CleanText(text);
        if (string.IsNullOrWhiteSpace(userId) || !_store.HasConversation(userId))
        {
            throw new HubException("This user has no open conversation.");
        }

        var message = _store.Add(userId, UserName, fromAdmin: true, cleaned);
        await Clients.Group(UserGroup(userId)).SendAsync("ReceiveMessage", message);
        await Clients.Group(AdminsGroup).SendAsync("ReceiveMessage", message);
    }

    private static string CleanText(string? text)
    {
        var cleaned = text?.Trim() ?? "";
        if (cleaned.Length == 0)
        {
            throw new HubException("Write a message first.");
        }

        if (cleaned.Length > ChatStore.MaximumMessageLength)
        {
            throw new HubException($"A message can have up to {ChatStore.MaximumMessageLength} characters.");
        }

        return cleaned;
    }
}

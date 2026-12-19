namespace Parko.Services;

public sealed record ChatMessage(
    string ConversationUserId,
    string SenderName,
    bool FromAdmin,
    string Text,
    DateTime SentAtUtc);

public sealed record ChatConversation(
    string UserId,
    string UserName,
    bool Online,
    IReadOnlyList<ChatMessage> Messages);

/// <summary>
/// In-memory chat state: one conversation per registered user, plus which users are connected.
/// History lives only as long as the application process; nothing is written to the database.
/// </summary>
public sealed class ChatStore
{
    public const int MaximumMessageLength = 500;
    private const int MaximumMessagesPerConversation = 100;

    private readonly object _gate = new();
    private readonly Dictionary<string, Entry> _entries = new();

    private sealed class Entry
    {
        public string UserName = "";
        public int Connections;
        // True while administrators have been told this user is online.
        public bool AnnouncedOnline;
        public List<ChatMessage> Messages = new();
    }

    /// <summary>Registers a connection. Returns true when administrators should be told the user came online.</summary>
    public bool UserConnected(string userId, string userName)
    {
        lock (_gate)
        {
            if (!_entries.TryGetValue(userId, out var entry))
            {
                entry = new Entry();
                _entries[userId] = entry;
            }

            entry.UserName = userName;
            entry.Connections++;
            if (entry.AnnouncedOnline)
            {
                return false;
            }

            entry.AnnouncedOnline = true;
            return true;
        }
    }

    /// <summary>Unregisters a connection. Returns true when it was the user's last one.</summary>
    public bool UserDisconnected(string userId)
    {
        lock (_gate)
        {
            if (!_entries.TryGetValue(userId, out var entry))
            {
                return false;
            }

            entry.Connections = Math.Max(0, entry.Connections - 1);
            return entry.Connections == 0;
        }
    }

    /// <summary>
    /// Called after a short grace period (page navigations reconnect the hub).
    /// Returns true when the user is really gone and administrators should be told.
    /// </summary>
    public bool TryMarkOffline(string userId)
    {
        lock (_gate)
        {
            if (!_entries.TryGetValue(userId, out var entry) || entry.Connections > 0)
            {
                return false;
            }

            var wasAnnounced = entry.AnnouncedOnline;
            entry.AnnouncedOnline = false;
            if (entry.Messages.Count == 0)
            {
                _entries.Remove(userId);
            }

            return wasAnnounced;
        }
    }

    public bool HasConversation(string userId)
    {
        lock (_gate)
        {
            return _entries.ContainsKey(userId);
        }
    }

    public ChatMessage Add(string userId, string senderName, bool fromAdmin, string text)
    {
        lock (_gate)
        {
            var message = new ChatMessage(userId, senderName, fromAdmin, text, DateTime.UtcNow);
            var messages = _entries[userId].Messages;
            messages.Add(message);
            if (messages.Count > MaximumMessagesPerConversation)
            {
                messages.RemoveRange(0, messages.Count - MaximumMessagesPerConversation);
            }

            return message;
        }
    }

    public IReadOnlyList<ChatMessage> GetMessages(string userId)
    {
        lock (_gate)
        {
            return _entries.TryGetValue(userId, out var entry) ? entry.Messages.ToList() : new List<ChatMessage>();
        }
    }

    public IReadOnlyList<ChatConversation> GetConversations()
    {
        lock (_gate)
        {
            return _entries
                .Select(pair => new ChatConversation(
                    pair.Key,
                    pair.Value.UserName,
                    pair.Value.Connections > 0,
                    pair.Value.Messages.ToList()))
                .OrderBy(conversation => conversation.UserName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
    }
}

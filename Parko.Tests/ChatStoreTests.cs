using Parko.Services;
using Xunit;

namespace Parko.Tests;

public class ChatStoreTests
{
    [Fact]
    public void First_connection_is_announced_and_further_connections_are_not()
    {
        var store = new ChatStore();

        Assert.True(store.UserConnected("u1", "sam"));
        Assert.False(store.UserConnected("u1", "sam"));
    }

    [Fact]
    public void Only_the_last_disconnect_reports_that_the_user_has_no_connections_left()
    {
        var store = new ChatStore();
        store.UserConnected("u1", "sam");
        store.UserConnected("u1", "sam");

        Assert.False(store.UserDisconnected("u1"));
        Assert.True(store.UserDisconnected("u1"));
    }

    [Fact]
    public void Reconnecting_before_the_grace_period_ends_does_not_mark_the_user_offline()
    {
        var store = new ChatStore();
        store.UserConnected("u1", "sam");
        store.UserDisconnected("u1");

        // The user navigated to another page and the hub reconnected.
        Assert.False(store.UserConnected("u1", "sam"));
        Assert.False(store.TryMarkOffline("u1"));
        Assert.True(Assert.Single(store.GetConversations()).Online);
    }

    [Fact]
    public void Marking_a_user_offline_announces_it_once_and_forgets_users_without_messages()
    {
        var store = new ChatStore();
        store.UserConnected("u1", "sam");
        store.UserDisconnected("u1");

        Assert.True(store.TryMarkOffline("u1"));
        Assert.False(store.TryMarkOffline("u1"));
        Assert.False(store.HasConversation("u1"));
        Assert.True(store.UserConnected("u1", "sam"));
    }

    [Fact]
    public void Conversations_with_messages_survive_going_offline()
    {
        var store = new ChatStore();
        store.UserConnected("u1", "sam");
        store.Add("u1", "sam", fromAdmin: false, "Hello");
        store.UserDisconnected("u1");

        Assert.True(store.TryMarkOffline("u1"));

        var conversation = Assert.Single(store.GetConversations());
        Assert.False(conversation.Online);
        Assert.Equal("Hello", Assert.Single(conversation.Messages).Text);
    }

    [Fact]
    public void Messages_keep_sender_and_direction_and_are_returned_in_order()
    {
        var store = new ChatStore();
        store.UserConnected("u1", "sam");

        var fromUser = store.Add("u1", "sam", fromAdmin: false, "Need help");
        var fromAdmin = store.Add("u1", "boss", fromAdmin: true, "On it");

        Assert.False(fromUser.FromAdmin);
        Assert.True(fromAdmin.FromAdmin);
        Assert.Equal("u1", fromAdmin.ConversationUserId);
        Assert.Equal(new[] { "Need help", "On it" }, store.GetMessages("u1").Select(message => message.Text));
    }

    [Fact]
    public void A_conversation_keeps_only_the_latest_hundred_messages()
    {
        var store = new ChatStore();
        store.UserConnected("u1", "sam");

        for (var i = 1; i <= 105; i++)
        {
            store.Add("u1", "sam", fromAdmin: false, $"m{i}");
        }

        var messages = store.GetMessages("u1");
        Assert.Equal(100, messages.Count);
        Assert.Equal("m6", messages[0].Text);
        Assert.Equal("m105", messages[^1].Text);
    }

    [Fact]
    public void Conversations_are_listed_by_user_name_with_their_online_state()
    {
        var store = new ChatStore();
        store.UserConnected("u2", "zoe");
        store.UserConnected("u1", "Adam");
        store.UserDisconnected("u2");

        var list = store.GetConversations();

        Assert.Equal(new[] { "Adam", "zoe" }, list.Select(conversation => conversation.UserName));
        Assert.Equal(new[] { true, false }, list.Select(conversation => conversation.Online));
    }
}

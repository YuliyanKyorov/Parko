(() => {
    "use strict";

    const panel = document.getElementById("chat-panel");
    if (!panel || typeof signalR === "undefined") return;

    const isAdmin = panel.dataset.isAdmin === "true";
    const els = {
        status: document.getElementById("chat-status"),
        close: document.getElementById("chat-close"),
        list: document.getElementById("chat-conversations"),
        title: document.getElementById("chat-title"),
        messages: document.getElementById("chat-messages"),
        error: document.getElementById("chat-error"),
        form: document.getElementById("chat-form"),
        input: document.getElementById("chat-input"),
        send: document.getElementById("chat-send"),
        toasts: document.getElementById("chat-toasts"),
        navButtons: document.querySelectorAll("[data-chat-toggle]"),
        badges: document.querySelectorAll("[data-chat-badge]")
    };

    // userId -> { userName, online, messages[] }. A normal user only has one entry: their own.
    const conversations = new Map();
    const OWN = "me";
    let selectedId = isAdmin ? null : OWN;
    let unreadWhileClosed = 0;
    let connected = false;

    const storage = {
        get: key => { try { return sessionStorage.getItem(key); } catch { return null; } },
        set: (key, value) => { try { sessionStorage.setItem(key, value); } catch { /* storage unavailable */ } }
    };

    const connection = new signalR.HubConnectionBuilder()
        .withUrl(panel.dataset.hubUrl)
        .withAutomaticReconnect([0, 1000, 3000, 10000])
        .build();

    // ---- helpers -------------------------------------------------------------------------
    const isOpen = () => !panel.hidden;

    function formatTime(iso) {
        const date = new Date(iso);
        return isNaN(date) ? "" : date.toLocaleTimeString([], { hour: "2-digit", minute: "2-digit" });
    }

    function unreadCount(conversation) {
        // Messages from the user that came after the last administrator reply.
        let count = 0;
        for (let i = conversation.messages.length - 1; i >= 0; i--) {
            if (conversation.messages[i].fromAdmin) break;
            count++;
        }
        return count;
    }

    function totalUnread() {
        if (!isAdmin) return unreadWhileClosed;
        let total = 0;
        conversations.forEach((conversation, id) => {
            if (!(isOpen() && id === selectedId)) total += unreadCount(conversation);
        });
        return total;
    }

    function updateBadges() {
        const total = totalUnread();
        els.badges.forEach(badge => {
            badge.textContent = total > 99 ? "99+" : String(total);
            badge.hidden = total === 0;
        });
    }

    function setStatus(text) { els.status.textContent = text; }

    function showError(text) {
        els.error.textContent = text || "";
        els.error.hidden = !text;
    }

    function toast(text, onClick) {
        const item = document.createElement("div");
        item.className = "chat-toast";
        item.textContent = text;
        item.addEventListener("click", () => { item.remove(); if (onClick) onClick(); });
        els.toasts.appendChild(item);
        setTimeout(() => item.remove(), 8000);
    }

    // ---- rendering -----------------------------------------------------------------------
    function messageElement(message) {
        const item = document.createElement("div");
        const mine = isAdmin ? message.fromAdmin : !message.fromAdmin;
        item.className = "chat-message" + (mine ? " mine" : "");
        const meta = document.createElement("small");
        const sender = message.fromAdmin ? "Administrator" : message.senderName;
        meta.textContent = `${sender} · ${formatTime(message.sentAtUtc)}`;
        const body = document.createElement("span");
        body.textContent = message.text; // textContent: user text is never interpreted as HTML
        item.append(meta, body);
        return item;
    }

    function renderMessages() {
        const conversation = conversations.get(selectedId);
        els.messages.replaceChildren();
        if (!conversation) {
            const empty = document.createElement("div");
            empty.className = "chat-empty";
            empty.textContent = isAdmin
                ? "No users in the chat yet. You will be notified when someone joins."
                : "Write a message to the administrator.";
            els.messages.appendChild(empty);
        } else if (conversation.messages.length === 0) {
            const empty = document.createElement("div");
            empty.className = "chat-system";
            empty.textContent = isAdmin ? "No messages yet." : "Write a message to the administrator.";
            els.messages.appendChild(empty);
        } else {
            conversation.messages.forEach(message => els.messages.appendChild(messageElement(message)));
        }
        els.messages.scrollTop = els.messages.scrollHeight;

        const canWrite = connected && (isAdmin ? !!conversation : true);
        els.input.disabled = !canWrite;
        els.send.disabled = !canWrite;
        if (isAdmin) {
            els.title.textContent = conversation ? conversation.userName + (conversation.online ? " (online)" : " (offline)") : "";
            els.input.placeholder = conversation ? "Reply to " + conversation.userName + "…" : "Select a user to reply…";
        }
    }

    function renderList() {
        if (!isAdmin) return;
        els.list.replaceChildren();
        if (conversations.size === 0) {
            const empty = document.createElement("li");
            empty.className = "chat-empty";
            empty.textContent = "Nobody yet.";
            els.list.appendChild(empty);
            return;
        }
        const sorted = [...conversations.entries()].sort((a, b) =>
            (b[1].online - a[1].online) || a[1].userName.localeCompare(b[1].userName));
        sorted.forEach(([id, conversation]) => {
            const li = document.createElement("li");
            const button = document.createElement("button");
            button.type = "button";
            button.className = "chat-conversation" + (id === selectedId ? " active" : "");
            const dot = document.createElement("span");
            dot.className = "chat-dot" + (conversation.online ? " online" : "");
            const name = document.createElement("span");
            name.className = "chat-name";
            name.textContent = conversation.userName;
            button.append(dot, name);
            const unread = id === selectedId && isOpen() ? 0 : unreadCount(conversation);
            if (unread > 0) {
                const count = document.createElement("span");
                count.className = "chat-unread";
                count.textContent = String(unread);
                button.appendChild(count);
            }
            button.addEventListener("click", () => selectConversation(id));
            li.appendChild(button);
            els.list.appendChild(li);
        });
    }

    function renderAll() {
        renderList();
        renderMessages();
        updateBadges();
    }

    function selectConversation(id) {
        selectedId = id;
        showError("");
        renderAll();
        els.input.focus();
    }

    // ---- open / close --------------------------------------------------------------------
    function openPanel() {
        panel.hidden = false;
        storage.set("parkoChatOpen", "1");
        unreadWhileClosed = 0;
        if (isAdmin && !conversations.has(selectedId)) {
            const firstUnread = [...conversations.entries()].find(([, c]) => unreadCount(c) > 0);
            const first = firstUnread || [...conversations.entries()][0];
            selectedId = first ? first[0] : null;
        }
        renderAll();
        els.input.focus();
    }

    function closePanel() {
        panel.hidden = true;
        storage.set("parkoChatOpen", "0");
        renderAll();
    }

    els.navButtons.forEach(button => button.addEventListener("click", () => (isOpen() ? closePanel() : openPanel())));
    els.close.addEventListener("click", closePanel);

    // ---- sending -------------------------------------------------------------------------
    els.form.addEventListener("submit", async event => {
        event.preventDefault();
        const text = els.input.value.trim();
        if (!text || !connected) return;
        showError("");
        els.send.disabled = true;
        try {
            if (isAdmin) {
                await connection.invoke("SendToUser", selectedId, text);
            } else {
                await connection.invoke("SendToAdmins", text);
            }
            els.input.value = "";
        } catch (error) {
            // HubException messages are readable; anything else gets a generic text.
            const match = /HubException: (.*)$/.exec(error && error.message ? error.message : "");
            showError(match ? match[1] : "The message could not be sent.");
        } finally {
            els.send.disabled = !connected;
            els.input.focus();
        }
    });

    // ---- server events -------------------------------------------------------------------
    connection.on("History", messages => {
        conversations.clear();
        conversations.set(OWN, { userName: "me", online: true, messages });
        renderAll();
    });

    connection.on("Conversations", list => {
        conversations.clear();
        list.forEach(item => conversations.set(item.userId, {
            userName: item.userName, online: item.online, messages: item.messages
        }));
        if (selectedId && !conversations.has(selectedId)) selectedId = null;
        renderAll();
    });

    connection.on("ReceiveMessage", message => {
        const key = isAdmin ? message.conversationUserId : OWN;
        let conversation = conversations.get(key);
        if (!conversation) {
            conversation = { userName: message.senderName, online: true, messages: [] };
            conversations.set(key, conversation);
        }
        conversation.messages.push(message);

        const incoming = isAdmin ? !message.fromAdmin : message.fromAdmin;
        if (incoming && !isOpen()) {
            if (!isAdmin) unreadWhileClosed++;
            toast(isAdmin ? `New message from ${message.senderName}` : "New message from the administrator", () => {
                if (isAdmin) selectedId = key;
                openPanel();
            });
        }
        renderAll();
    });

    // Administrators only: a registered user entered the chat.
    connection.on("UserJoined", info => {
        const existing = conversations.get(info.userId);
        if (existing) {
            existing.online = true;
            existing.userName = info.userName;
        } else {
            conversations.set(info.userId, { userName: info.userName, online: true, messages: [] });
        }
        toast(`${info.userName} has joined the chat`, () => { selectedId = info.userId; openPanel(); });
        renderAll();
    });

    connection.on("UserLeft", userId => {
        const conversation = conversations.get(userId);
        if (!conversation) return;
        conversation.online = false;
        if (conversation.messages.length === 0) conversations.delete(userId);
        if (selectedId === userId && !conversations.has(userId)) selectedId = null;
        renderAll();
    });

    // ---- connection lifecycle ------------------------------------------------------------
    connection.onreconnecting(() => { connected = false; setStatus("Reconnecting…"); renderMessages(); });
    connection.onreconnected(() => { connected = true; setStatus("Online"); renderMessages(); });
    connection.onclose(() => { connected = false; setStatus("Disconnected. Reload the page to reconnect."); renderMessages(); });

    async function start() {
        try {
            await connection.start();
            connected = true;
            setStatus("Online");
        } catch {
            connected = false;
            setStatus("Cannot connect to the chat.");
            setTimeout(start, 5000);
        }
        renderAll();
    }

    start().then(() => {
        if (storage.get("parkoChatOpen") === "1") openPanel();
    });
})();

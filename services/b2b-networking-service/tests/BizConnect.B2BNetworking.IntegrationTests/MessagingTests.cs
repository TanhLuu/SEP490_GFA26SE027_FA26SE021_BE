using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using BizConnect.B2BNetworking.API.Controllers;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Messaging;
using BizConnect.B2BNetworking.Application.Networking;
using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace BizConnect.B2BNetworking.IntegrationTests;

public sealed class MessagingTests
{
    [Fact]
    public async Task Messaging_FullFlow_PrivateChatReplyReceiptUnreadAndRealtime()
    {
        await using var f = Factory(storage: true); await f.InitializeAsync(); var pair = await Connected(f);
        var account = Guid.NewGuid(); using var a = Client(f, pair.A, account); using var b = Client(f, pair.B);
        var c = await Open(a, pair.A, pair.Connection.ConnectionId);
        Assert.Equal(c, await Open(b, pair.B, pair.Connection.ConnectionId));
        await f.InspectAsync(async db => Assert.Single(await db.Conversations.ToListAsync()));
        using var recipient = await Socket(f, pair.B); using var stranger = await Socket(f, Guid.NewGuid());
        Assert.True((await Subscribe(stranger, c.ConversationId)).TryGetProperty("error", out _));
        foreach (var role in new[] { "ASSOCIATION_ADMIN", "SUPER_ADMIN" })
        {
            using var adminSocket = await Socket(f, pair.A, role);
            Assert.True((await Subscribe(adminSocket, c.ConversationId)).TryGetProperty("error", out _));
            using var admin = Client(f, pair.A, role: role);
            Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(Messages(pair.A, c.ConversationId))).StatusCode);
        }
        Assert.False((await Subscribe(recipient, c.ConversationId)).TryGetProperty("error", out _));
        f.Sql.FailOutboxWrites = true;
        Assert.Equal(HttpStatusCode.InternalServerError, (await a.PostAsJsonAsync(Messages(pair.A, c.ConversationId), new SendMessageInput("TEXT", "Rolled back"))).StatusCode);
        f.Sql.FailOutboxWrites = false;
        var text = await Read<MessageView>(await a.PostAsJsonAsync(Messages(pair.A, c.ConversationId), new
        {
            messageType = "TEXT",
            content = "Realtime private",
            senderCompanyId = Guid.NewGuid(),
            senderAccountId = Guid.NewGuid()
        }), HttpStatusCode.Created);
        Assert.Equal(pair.A, text.SenderCompanyId); Assert.Equal(account, text.SenderAccountId);
        var push = await Receive(recipient);
        Assert.Equal("MessageSent", push.GetProperty("target").GetString());
        var payload = push.GetProperty("arguments")[0];
        Assert.Equal(text.MessageId, payload.GetProperty("messageId").GetGuid());
        Assert.Equal(text.ConversationId, payload.GetProperty("conversationId").GetGuid());
        Assert.False(payload.TryGetProperty("content", out _));
        Assert.False(payload.TryGetProperty("attachment", out _));
        await f.InspectAsync(async db =>
        {
            Assert.Equal(text.MessageId, (await db.Messages.SingleAsync()).MessageId);
            Assert.Empty(await db.MessageReceipts.ToListAsync());
            Assert.DoesNotContain("Realtime private", (await db.Outbox.SingleAsync(x => x.AggregateId == text.MessageId)).Payload);
        });
        var upload = Guid.NewGuid(); f.Messaging.Upload(upload, account, pair.A);
        Assert.Equal(HttpStatusCode.BadRequest, (await a.PostAsJsonAsync(Messages(pair.A, c.ConversationId), new SendMessageInput("FILE", UploadIds: [Guid.NewGuid()]))).StatusCode);
        var file = await Read<MessageView>(await a.PostAsJsonAsync(Messages(pair.A, c.ConversationId),
            new SendMessageInput("FILE", "Caption", UploadIds: [upload])), HttpStatusCode.Created);
        Assert.Single(file.Attachments); Assert.DoesNotContain("ObjectKey", JsonSerializer.Serialize(file));
        var reply = await Read<MessageView>(await b.PostAsJsonAsync(Messages(pair.B, c.ConversationId), new SendMessageInput("TEXT", "Reply", text.MessageId)), HttpStatusCode.Created);
        Assert.Equal(text.MessageId, reply.ReplyToMessageId);
        // A separate conversation supplies an actual inaccessible reference, rather than only an unknown ID.
        var otherPair = await Connected(f); using var other = Client(f, otherPair.A);
        var otherChat = await Open(other, otherPair.A, otherPair.Connection.ConnectionId);
        var hidden = await Send(other, otherPair.A, otherChat.ConversationId, "Hidden");
        Assert.Equal(HttpStatusCode.BadRequest, (await b.PostAsJsonAsync(Messages(pair.B, c.ConversationId), new SendMessageInput("TEXT", "Invalid", hidden.MessageId))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(Messages(otherPair.A, c.ConversationId))).StatusCode);
        Assert.Equal(3, (await b.GetFromJsonAsync<PagedResult<MessageView>>(Messages(pair.B, c.ConversationId)))!.TotalCount);
        Assert.Equal(2, (await b.GetFromJsonAsync<UnreadCountView>(Unread(pair.B)))!.Count);
        var delivered = await Ack(b, pair.B, c.ConversationId, text.MessageId, "delivered");
        Assert.Equal(delivered, await Ack(b, pair.B, c.ConversationId, text.MessageId, "delivered"));
        Assert.Equal(2, (await b.GetFromJsonAsync<UnreadCountView>(Unread(pair.B)))!.Count);
        var senderDelivered = (await a.GetFromJsonAsync<PagedResult<MessageView>>(Messages(pair.A, c.ConversationId)))!.Items.Single(x => x.MessageId == text.MessageId);
        Assert.Equal(delivered, senderDelivered.PartnerReceipt); Assert.Null(senderDelivered.OwnReceipt);
        Assert.Equal(HttpStatusCode.Forbidden, (await a.PostAsync(AckRoute(pair.A, c.ConversationId, text.MessageId, "read"), null)).StatusCode);
        var read = await Ack(b, pair.B, c.ConversationId, text.MessageId, "read");
        Assert.Equal(delivered.DeliveredAt, read.DeliveredAt); Assert.True(read.DeliveredAt <= read.ReadAt);
        Assert.Equal(read, await Ack(b, pair.B, c.ConversationId, text.MessageId, "read"));
        var senderRead = (await a.GetFromJsonAsync<PagedResult<MessageView>>(Messages(pair.A, c.ConversationId)))!.Items.Single(x => x.MessageId == text.MessageId);
        Assert.Equal(read, senderRead.PartnerReceipt);
        var recipientRead = (await b.GetFromJsonAsync<PagedResult<MessageView>>(Messages(pair.B, c.ConversationId)))!.Items.Single(x => x.MessageId == text.MessageId);
        Assert.Equal(read, recipientRead.OwnReceipt); Assert.Null(recipientRead.PartnerReceipt);
        using var otherSender = Client(f, pair.A);
        Assert.Null((await otherSender.GetFromJsonAsync<PagedResult<MessageView>>(Messages(pair.A, c.ConversationId)))!.Items.Single(x => x.MessageId == text.MessageId).PartnerReceipt);
        Assert.Equal(1, (await b.GetFromJsonAsync<UnreadCountView>(Unread(pair.B)))!.Count);
        using var anotherAccount = Client(f, pair.B);
        Assert.Equal(2, (await anotherAccount.GetFromJsonAsync<UnreadCountView>(Unread(pair.B)))!.Count);
        await f.SendAsync(FoundationFactory.Company(pair.A, version: 2, status: "SUSPENDED"));
        Assert.Equal(HttpStatusCode.Forbidden, (await a.PostAsJsonAsync(Messages(pair.A, c.ConversationId), new SendMessageInput("TEXT", "Suspended send"))).StatusCode);
        Assert.Equal(3, (await a.GetFromJsonAsync<PagedResult<MessageView>>(Messages(pair.A, c.ConversationId)))!.TotalCount);
        await f.SendAsync(FoundationFactory.Company(pair.A, version: 3));
        await Read<ConnectionView>(await a.PostAsJsonAsync(ConnectionRoute(pair.A, pair.Connection.ConnectionId) + "/close", new ConnectionTransitionInput(1)));
        Assert.Equal(HttpStatusCode.Conflict, (await a.PostAsJsonAsync(Messages(pair.A, c.ConversationId), new SendMessageInput("TEXT", "Denied"))).StatusCode);
        Assert.Equal(3, (await b.GetFromJsonAsync<PagedResult<MessageView>>(Messages(pair.B, c.ConversationId)))!.TotalCount);
        var unavailable = new DeferredPrivateMessageAttachmentStore();
        Assert.Equal(503, (await Assert.ThrowsAsync<RequestFailure>(() => unavailable.GetAccessAsync(f.Messaging.Uploads[upload].Metadata, Now.AddMinutes(1), default))).Status);
    }


    private static readonly DateTimeOffset Now = new(2026, 10, 7, 13, 0, 0, TimeSpan.Zero);
    private static FoundationFactory Factory(bool storage = false) => new(new Clock(), verifiedStorage: storage);
    private sealed class Clock : IClock { public DateTimeOffset UtcNow => Now; }
    private static HttpClient Client(FoundationFactory f, Guid company, Guid? account = null, string role = "BUSINESS_OWNER")
    { var c = f.CreateClient(); c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", FoundationFactory.Token(company, role: role, accountId: account)); return c; }
    private static async Task<(Guid A, Guid B, ConnectionView Connection)> Connected(FoundationFactory f, bool accept = true)
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid(); var tenant = Guid.NewGuid();
        foreach (var company in new[] { a, b }) { await f.SendAsync(FoundationFactory.Company(company)); await f.SendAsync(FoundationFactory.Membership(tenant, company)); }
        using var from = Client(f, a); using var to = Client(f, b);
        var connection = await Read<ConnectionView>(await from.PostAsJsonAsync($"/api/companies/{a}/b2b/connections", new ConnectionRequestInput(b, tenant, "DIRECT")));
        if (accept) connection = await Read<ConnectionView>(await to.PostAsJsonAsync(ConnectionRoute(b, connection.ConnectionId) + "/accept", new ConnectionTransitionInput(0)));
        return (a, b, connection);
    }
    private static string Base(Guid company) => $"/api/companies/{company}/b2b";
    private static string ConnectionRoute(Guid company, Guid connection) => Base(company) + "/connections/" + connection;
    private static string ByConnection(Guid company, Guid connection) => ConnectionRoute(company, connection) + "/conversation";
    private static string Chat(Guid company, Guid conversation) => Base(company) + "/conversations/" + conversation;
    private static string Messages(Guid company, Guid conversation) => Chat(company, conversation) + "/messages";
    private static string Unread(Guid company) => Base(company) + "/messages/unread-count";
    private static string Access(Guid company, Guid attachment) => Base(company) + "/attachments/" + attachment + "/access";
    private static string AckRoute(Guid company, Guid conversation, Guid message, string action) => Messages(company, conversation) + "/" + message + "/" + action;
    private static async Task<ConversationView> Open(HttpClient client, Guid company, Guid connection) => await Read<ConversationView>(await client.PostAsync(ByConnection(company, connection), null));
    private static async Task<MessageView> Send(HttpClient client, Guid company, Guid conversation, string content) =>
        await Read<MessageView>(await client.PostAsJsonAsync(Messages(company, conversation), new SendMessageInput("TEXT", content)), HttpStatusCode.Created);
    private static async Task<ReceiptView> Ack(HttpClient client, Guid company, Guid conversation, Guid message, string action) =>
        await Read<ReceiptView>(await client.PostAsync(AckRoute(company, conversation, message, action), null));
    private static async Task<T> Read<T>(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    { Assert.Equal(expected, response.StatusCode); return (await response.Content.ReadFromJsonAsync<T>())!; }
    private static async Task<WebSocket> Socket(FoundationFactory f, Guid company, string role = "BUSINESS_OWNER")
    {
        var client = f.Server.CreateWebSocketClient();
        client.ConfigureRequest = request => request.Headers.Authorization = "Bearer " + FoundationFactory.Token(company, role: role);
        var socket = await client.ConnectAsync(new Uri("ws://localhost/hubs/b2b-messages?transport=WebSockets"), CancellationToken.None);
        await Write(socket, new { protocol = "json", version = 1 });
        _ = await Receive(socket); return socket;
    }
    private static async Task<JsonElement> Subscribe(WebSocket socket, Guid conversation)
    {
        await Write(socket, new { type = 1, invocationId = "1", target = "Subscribe", arguments = new[] { conversation } });
        return await Receive(socket);
    }
    private static Task Write(WebSocket socket, object value) => socket.SendAsync(
        new ArraySegment<byte>(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value) + "\u001e")), WebSocketMessageType.Text, true, CancellationToken.None);
    private static async Task<JsonElement> Receive(WebSocket socket)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var buffer = new byte[16384]; using var stream = new MemoryStream(); WebSocketReceiveResult result;
        do { result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), deadline.Token); stream.Write(buffer, 0, result.Count); } while (!result.EndOfMessage);
        var json = Encoding.UTF8.GetString(stream.ToArray()).Split('\u001e', StringSplitOptions.RemoveEmptyEntries)[0];
        return JsonDocument.Parse(json).RootElement.Clone();
    }
}

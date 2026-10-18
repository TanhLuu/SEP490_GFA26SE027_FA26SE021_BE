using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Runtime.CompilerServices;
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
        await using var f = Factory(); await f.InitializeAsync(); var pair = await Connected(f);
        var account = Guid.NewGuid(); using var a = Client(f, pair.A, account); using var b = Client(f, pair.B);
        var c = await Open(a, pair.A, pair.Connection.ConnectionId);
        Assert.Equal(c, await Open(b, pair.B, pair.Connection.ConnectionId));
        await f.InspectAsync(async db => Assert.Single(await db.Conversations.ToListAsync()));
        using var recipient = await Socket(f, pair.B); using var stranger = await Socket(f, Guid.NewGuid());
        using var associationAdmin = await Socket(f, pair.A, "ASSOCIATION_ADMIN");
        using var superAdmin = await Socket(f, pair.A, "SUPER_ADMIN");
        var excludedSockets = new[] { stranger, associationAdmin, superAdmin };
        // The hub silently ignores unauthorized subscriptions. Verify delivery isolation below.
        foreach (var socket in excludedSockets)
            Assert.Equal(3, (await Subscribe(socket, c.ConversationId)).GetProperty("type").GetInt32());
        foreach (var role in new[] { "ASSOCIATION_ADMIN", "SUPER_ADMIN" })
        {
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
        await Task.WhenAll(excludedSockets.Select(async socket =>
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Receive(socket, TimeSpan.FromMilliseconds(400)))));
        await f.InspectAsync(async db =>
        {
            Assert.Equal(text.MessageId, (await db.Messages.SingleAsync()).MessageId);
            Assert.Empty(await db.MessageReceipts.ToListAsync());
            Assert.DoesNotContain("Realtime private", (await db.Outbox.SingleAsync(x => x.AggregateId == text.MessageId)).Payload);
        });
        Assert.Equal(HttpStatusCode.BadRequest, (await a.PostAsJsonAsync(Messages(pair.A, c.ConversationId), new SendMessageInput("FILE"))).StatusCode);
        using var body = FileBody("document.pdf", Pdf, "Caption");
        var file = await Read<MessageView>(await a.PostAsync(Messages(pair.A, c.ConversationId) + "/files", body), HttpStatusCode.Created);
        var attachment = file.Attachments.Single();
        var download = await b.GetAsync(Access(pair.B, attachment.MessageAttachmentId));
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal(Pdf, await download.Content.ReadAsByteArrayAsync());
        Assert.True(download.Headers.CacheControl!.NoStore);
        Assert.Equal("application/pdf", download.Content.Headers.ContentType!.MediaType);
        var strangerCompany = Guid.NewGuid(); using var outsider = Client(f, strangerCompany);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync(Access(strangerCompany, attachment.MessageAttachmentId))).StatusCode);
        foreach (var role in new[] { "ASSOCIATION_ADMIN", "SUPER_ADMIN" })
        {
            using var admin = Client(f, pair.A, role: role);
            Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(Access(pair.A, attachment.MessageAttachmentId))).StatusCode);
        }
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

    }


    private static readonly byte[] Pdf = Encoding.ASCII.GetBytes("%PDF-1.4\n1 0 obj << /Type /Catalog >> endobj\n%%EOF");
    private static MultipartFormDataContent FileBody(string name, byte[] content, string? caption = null)
    {
        var form = new MultipartFormDataContent();
        if (caption is not null) form.Add(new StringContent(caption), "content");
        form.Add(new ByteArrayContent(content), "files", name);
        return form;
    }

    [Fact]
    public async Task Files_RejectInvalidTypesAndRollbackStorageWithMessage()
    {
        await using var f = Factory(); await f.InitializeAsync(); var pair = await Connected(f);
        using var a = Client(f, pair.A); var chat = await Open(a, pair.A, pair.Connection.ConnectionId);
        foreach (var item in new[] { ("file.exe", Pdf), ("fake.pdf", Encoding.ASCII.GetBytes("not a PDF")), ("sheet.xlsx", Pdf) })
        {
            using var body = FileBody(item.Item1, item.Item2);
            Assert.Equal(HttpStatusCode.BadRequest, (await a.PostAsync(Messages(pair.A, chat.ConversationId) + "/files", body)).StatusCode);
        }
        using var overCount = new MultipartFormDataContent();
        for (var i = 0; i < 6; i++) overCount.Add(new ByteArrayContent(Pdf), "files", $"file{i}.pdf");
        Assert.Equal(HttpStatusCode.BadRequest, (await a.PostAsync(Messages(pair.A, chat.ConversationId) + "/files", overCount)).StatusCode);
        f.Sql.FailOutboxWrites = true;
        using var failed = FileBody("rollback.pdf", Pdf);
        Assert.Equal(HttpStatusCode.InternalServerError, (await a.PostAsync(Messages(pair.A, chat.ConversationId) + "/files", failed)).StatusCode);
        f.Sql.FailOutboxWrites = false;
        Assert.Empty(Directory.GetFiles(f.AttachmentStoragePath));
        await f.InspectAsync(async db => { Assert.Empty(await db.MessageAttachments.ToListAsync()); Assert.Empty(await db.Messages.ToListAsync()); });
        await Read<ConnectionView>(await a.PostAsJsonAsync(ConnectionRoute(pair.A, pair.Connection.ConnectionId) + "/block", new ConnectionTransitionInput(1)));
        using var blocked = FileBody("blocked.pdf", Pdf);
        Assert.Equal(HttpStatusCode.Conflict, (await a.PostAsync(Messages(pair.A, chat.ConversationId) + "/files", blocked)).StatusCode);
        Assert.Empty(Directory.GetFiles(f.AttachmentStoragePath));
    }

    private static readonly DateTimeOffset Now = new(2026, 10, 7, 13, 0, 0, TimeSpan.Zero);
    private static FoundationFactory Factory() => new(new Clock(), memberBenefits: new TestMemberBenefits());
    private sealed class TestMemberBenefits : Application.MembershipBenefits.IMemberBenefitBoundary
    {
        public Task<Application.MembershipBenefits.MemberBenefitResult> ConsumeAsync(Application.MembershipBenefits.MemberBenefitRequest request, CancellationToken ct) => Task.FromResult(new Application.MembershipBenefits.MemberBenefitResult(true, null, 0, null, null));
        public Task ReleaseAsync(Application.MembershipBenefits.MemberBenefitRequest request, CancellationToken ct) => Task.CompletedTask;
        public Task RegisterExistingAsync(Guid tenant, Guid company, string code, IReadOnlyList<string> references, CancellationToken ct) => Task.CompletedTask;
    }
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
    private static string Access(Guid company, Guid attachment) => Base(company) + "/attachments/" + attachment + "/content";
    private static string AckRoute(Guid company, Guid conversation, Guid message, string action) => Messages(company, conversation) + "/" + message + "/" + action;
    private static async Task<ConversationView> Open(HttpClient client, Guid company, Guid connection) => await Read<ConversationView>(await client.PostAsync(ByConnection(company, connection), null));
    private static async Task<MessageView> Send(HttpClient client, Guid company, Guid conversation, string content) =>
        await Read<MessageView>(await client.PostAsJsonAsync(Messages(company, conversation), new SendMessageInput("TEXT", content)), HttpStatusCode.Created);
    private static async Task<ReceiptView> Ack(HttpClient client, Guid company, Guid conversation, Guid message, string action) =>
        await Read<ReceiptView>(await client.PostAsync(AckRoute(company, conversation, message, action), null));
    private static async Task<T> Read<T>(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    { Assert.True(expected == response.StatusCode, $"Expected {expected}, got {response.StatusCode}: {await response.Content.ReadAsStringAsync()}"); return (await response.Content.ReadFromJsonAsync<T>())!; }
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
    private static readonly ConditionalWeakTable<WebSocket, Queue<JsonElement>> SocketFrames = new();
    private static async Task<JsonElement> Receive(WebSocket socket, TimeSpan? timeout = null)
    {
        using var deadline = new CancellationTokenSource(timeout ?? TimeSpan.FromSeconds(15));
        var pending = SocketFrames.GetOrCreateValue(socket);
        while (true)
        {
            while (pending.TryDequeue(out var frame))
            {
                if (frame.TryGetProperty("type", out var type) && type.GetInt32() == 6) continue; // Heartbeat, not an invocation reply.
                return frame;
            }
            var buffer = new byte[16384]; using var stream = new MemoryStream(); WebSocketReceiveResult result;
            do { result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), deadline.Token); stream.Write(buffer, 0, result.Count); } while (!result.EndOfMessage);
            foreach (var record in Encoding.UTF8.GetString(stream.ToArray()).Split('\u001e', StringSplitOptions.RemoveEmptyEntries))
            {
                using var document = JsonDocument.Parse(record);
                pending.Enqueue(document.RootElement.Clone());
            }
        }
    }

}

using System.Net;
using System.Net.Http.Json;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Messaging;
using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;
using static BizConnect.B2BNetworking.IntegrationTests.PostgreSql.PostgresCases;

namespace BizConnect.B2BNetworking.IntegrationTests.PostgreSql;

[Collection("PostgresVerification"), Trait("Category", "PostgresVerification")]
public sealed class PersonalChatHistoryTests(PostgresFixture fixture)
{
    [Fact]
    public async Task Clear_hides_only_callers_history_and_files_without_deleting_messages_or_hiding_new_messages()
    {
        await using var database = await fixture.DatabaseAsync(); var w = await Seed(database, true);
        await using var f = Factory(database, w); using var a = Client(f, w.A, w.AccountA); using var b = Client(f, w.B, w.AccountB);
        var chat = await Ok<ConversationView>(a.PostAsJsonAsync($"{Root(w.A)}/connections/{w.Connection.ConnectionId}/conversation", new { }));
        string Route(Guid company) => $"{Root(company)}/conversations/{chat.ConversationId}";
        async Task<MessageView> Send(HttpClient client, Guid company, string text) =>
            await Ok<MessageView>(client.PostAsJsonAsync(Route(company)+"/messages", new { messageType="TEXT", content=text }), HttpStatusCode.Created);
        async Task<PagedResult<MessageView>> Page(HttpClient client, Guid company) =>
            (await client.GetFromJsonAsync<PagedResult<MessageView>>(Route(company)+"/messages"))!;
        var first = await Send(a, w.A, "Old own text"); var second = await Send(b, w.B, "Old partner text");
        Guid attachmentId;
        await using (var db=database.Context())
        {
            var file=MessageAttachment.Create(second.MessageId,new("proof.pdf","test/private/proof.pdf","application/pdf",20,new string('a',64)));
            attachmentId=file.MessageAttachmentId;db.MessageAttachments.Add(file);await db.SaveChangesAsync();
        }
        Assert.Equal(1,(await b.GetFromJsonAsync<UnreadCountView>($"{Root(w.B)}/messages/unread-count"))!.Count);
        var request = Guid.NewGuid(); var payload = new { clientRequestId=request };
        var cleared=await Ok<ConversationHistoryClearedView>(a.PostAsJsonAsync(Route(w.A)+"/clear-history",payload));
        Assert.Empty((await Page(a,w.A)).Items);Assert.Equal(0,(await Page(a,w.A)).TotalCount);
        Assert.Equal(2,(await Page(b,w.B)).TotalCount);
        using var sameCompanyOtherAccount=Client(f,w.A,Guid.NewGuid());Assert.Equal(2,(await Page(sameCompanyOtherAccount,w.A)).TotalCount);
        Assert.Equal(0,(await a.GetFromJsonAsync<UnreadCountView>($"{Root(w.A)}/messages/unread-count"))!.Count);
        Assert.Equal(HttpStatusCode.NotFound,(await a.PostAsJsonAsync(Route(w.A)+$"/messages/{second.MessageId}/read",new{})).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await a.GetAsync($"{Root(w.A)}/attachments/{attachmentId}/content")).StatusCode);
        await using (var db=database.Context())
        {
            var repository=new MessagingRepository(db);
            Assert.Null(await repository.GetAccessibleAttachmentAsync(w.A,w.AccountA,attachmentId,default));
            Assert.NotNull(await repository.GetAccessibleAttachmentAsync(w.B,w.AccountB,attachmentId,default));
            Assert.Equal(2,await db.Messages.CountAsync());Assert.Single(await db.Conversations.ToListAsync());
            Assert.Equal(ConnectionStatus.CONNECTED,(await db.Connections.SingleAsync()).Status);
            Assert.Equal(2,await db.Messages.Select(m=>m.Sequence).Distinct().CountAsync());
        }
        // The clock deliberately stays frozen: monotonic persisted message order, not timestamps,
        // distinguishes a new message. Retrying the old request must not clear this new message.
        var newest=await Send(b,w.B,"New message after clear");
        var replay=await Ok<ConversationHistoryClearedView>(a.PostAsJsonAsync(Route(w.A)+"/clear-history",payload));
        Assert.Equal(cleared,replay);Assert.Equal(newest.MessageId,Assert.Single((await Page(a,w.A)).Items).MessageId);
        Assert.Equal(3,(await Page(b,w.B)).TotalCount);
        await using (var db=database.Context()) Assert.Single(await db.ConversationHistoryClears.ToListAsync());
    }

    [Fact]
    public async Task Nonparticipants_and_admins_cannot_clear_history_and_request_retries_cannot_cross_accounts()
    {
        await using var database=await fixture.DatabaseAsync();var w=await Seed(database,true);
        await using var f=Factory(database,w);using var a=Client(f,w.A,w.AccountA);using var b=Client(f,w.B,w.AccountB);
        var chat=await Ok<ConversationView>(a.PostAsJsonAsync($"{Root(w.A)}/connections/{w.Connection.ConnectionId}/conversation",new{}));
        var request=Guid.NewGuid();string Clear(Guid company)=>$"{Root(company)}/conversations/{chat.ConversationId}/clear-history";
        using var outsider=Client(f,w.Other,Guid.NewGuid());
        Assert.Equal(HttpStatusCode.NotFound,(await outsider.PostAsJsonAsync(Clear(w.Other),new{clientRequestId=request})).StatusCode);
        foreach(var role in new[]{"SUPER_ADMIN","ASSOCIATION_ADMIN"})
        {
            using var admin=Client(f,w.A,w.AccountA,w.Tenant,role);
            Assert.Equal(HttpStatusCode.Forbidden,(await admin.PostAsJsonAsync(Clear(w.A),new{clientRequestId=request})).StatusCode);
        }
        Assert.Equal(HttpStatusCode.BadRequest,(await a.PostAsJsonAsync(Clear(w.A),new{clientRequestId=Guid.Empty})).StatusCode);
        var responses=await Task.WhenAll(a.PostAsJsonAsync(Clear(w.A),new{clientRequestId=request}),a.PostAsJsonAsync(Clear(w.A),new{clientRequestId=request}));
        Assert.Contains(responses,r=>r.StatusCode==HttpStatusCode.OK);
        Assert.All(responses,r=>Assert.Contains(r.StatusCode,new[]{HttpStatusCode.OK,HttpStatusCode.Conflict}));
        foreach(var response in responses)response.Dispose();
        await Ok<ConversationHistoryClearedView>(a.PostAsJsonAsync(Clear(w.A),new{clientRequestId=request}));
        Assert.Equal(HttpStatusCode.Conflict,(await b.PostAsJsonAsync(Clear(w.B),new{clientRequestId=request})).StatusCode);
        await using var db=database.Context();Assert.Single(await db.ConversationHistoryClears.ToListAsync());
    }
}

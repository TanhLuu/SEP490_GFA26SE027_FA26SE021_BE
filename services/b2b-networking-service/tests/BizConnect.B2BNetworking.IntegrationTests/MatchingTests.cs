using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Matching;
using BizConnect.B2BNetworking.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;
namespace BizConnect.B2BNetworking.IntegrationTests;

public sealed class MatchingTests
{
    [Fact]
    public async Task AiMatchingBoundary_AuthorizationPrivacyRevalidationAndFailClosed()
    {
        await using var f = Factory(); await f.InitializeAsync(); var s = await Seed(f);
        var foreign = Guid.NewGuid(); await Company(f, Guid.NewGuid(), foreign);
        var inactive = Guid.NewGuid(); await Company(f, s.Tenant, inactive, status: "DEACTIVATED");
        var suspendedMember = Guid.NewGuid(); await Company(f, s.Tenant, suspendedMember, membership: "SUSPENDED");
        var stale = Guid.NewGuid(); await Company(f, s.Tenant, stale);
        using var owner = Client(f, s.Owner); using var other = Client(f, s.Candidate);
        using var manager = Client(f, s.Owner, s.Tenant, "ASSOCIATION_ADMIN");
        using var wrongManager = Client(f, s.Owner, Guid.NewGuid(), "ASSOCIATION_ADMIN");
        await Status(other, NeedPath(s), new { tenantId = s.Tenant }, HttpStatusCode.Forbidden);
        await Status(owner, NeedPath(s), new { tenantId = Guid.NewGuid() }, HttpStatusCode.Forbidden);
        await Status(owner, OpportunityPath(s), new { }, HttpStatusCode.Forbidden);
        await Status(wrongManager, OpportunityPath(s), new { }, HttpStatusCode.Forbidden);
        Assert.Empty(f.Matching.Captured);
        var token = "private-qr-token-marker"; var hash = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        await f.InspectAsync(async db =>
        {
            var connection = Connection.Request(s.Owner, s.Candidate, Now); connection.Transition(s.Candidate, "CONNECTED", 0, Now);
            var conversation = Conversation.Open(connection, s.Owner, Now);
            var message = Message.Send(conversation.ConversationId, Guid.NewGuid(), s.Owner, "FILE", "private-message-marker", null, 1, 10000, Now);
            var outcome = ConnectionOutcome.Report(connection.ConnectionId, s.Owner, "OTHER", "private-outcome-marker", Now);
            db.Connections.Add(connection); db.Conversations.Add(conversation); db.Messages.Add(message);
            db.MessageAttachments.Add(MessageAttachment.Create(message.MessageId, new("secret.txt", "private-attachment-key-marker", "text/plain", 1, new string('a', 64))));
            db.MessageReceipts.Add(MessageReceipt.Create(message.MessageId, Guid.NewGuid()));
            db.Meetings.Add(Meeting.Create(connection.ConnectionId, Guid.NewGuid(), "private-meeting-title-marker", "private-meeting-description-marker",
                "ONLINE", null, "https://example.com/private-meeting-url-marker", Now.AddDays(1), Now.AddDays(1).AddHours(1), Now));
            db.ConnectionOutcomes.Add(outcome);
            db.OutcomeConfirmations.Add(OutcomeConfirmation.Respond(outcome.ConnectionOutcomeId, s.Candidate, "ACKNOWLEDGED", "private-confirmation-marker", Now));
            db.BusinessCards.Add(BusinessCard.Issue(s.Owner, Guid.NewGuid(), "private-card-name-marker", null, hash, Now, null));
            (await db.Companies.SingleAsync(x => x.CompanyId == s.Candidate)).LogoObjectKey = "private-logo-key-marker";
            await db.SaveChangesAsync();
        });

        f.Matching.OnCall = _ => f.InspectAsync(async db =>
        {
            (await db.Companies.SingleAsync(c => c.CompanyId == stale)).Status = "DEACTIVATED"; await db.SaveChangesAsync();
        });
        f.Matching.Result = ctx => Result(ctx, new(s.Candidate, 4, 0.25, "Override ranking"), new(foreign, 1, 900),
            new(inactive, 2, 800), new(Guid.NewGuid(), 3, 700), new(stale, 5, 600));
        var before = await Snapshot(f); f.Sql.Commands.Clear();
        var response = await Recommend(owner, NeedPath(s), new { tenantId = s.Tenant });
        var context = Assert.Single(f.Matching.Captured);
        Assert.Equal(s.Tenant, context.TenantId);
        Assert.Equal(new[] { s.Candidate, stale }.Order(), context.Candidates.Select(c => c.CompanyId).Order());
        var item = Assert.Single(response.Items);
        Assert.Equal(s.Candidate, item.CompanyId); Assert.Equal(4, item.Rank); Assert.Equal(0.25, item.LexicalScore);
        Assert.Equal("DEFERRED", response.ExplanationStatus); Assert.DoesNotContain("Override", JsonSerializer.Serialize(response));
        f.Matching.OnCall = null;
        await Recommend(manager, OpportunityPath(s), new { });
        var serialized = JsonSerializer.Serialize(f.Matching.Captured) + JsonSerializer.Serialize(response);
        foreach (var marker in new[] { "private-", token, Convert.ToBase64String(hash), "AccountId", "ObjectKey", "QrToken", "MeetingUrl" })
            Assert.DoesNotContain(marker, serialized);
        foreach (var table in new[] { "Message", "Meeting", "ConnectionOutcome", "OutcomeConfirmation", "BusinessCard", "Outbox" })
            Assert.DoesNotContain(f.Sql.Commands, sql => sql.Contains("FROM \"" + table, StringComparison.Ordinal));
        Assert.Equal(before, await Snapshot(f));
        await using var production = Factory(fake: false); await production.InitializeAsync(); var prod = await Seed(production);
        using var prodOwner = Client(production, prod.Owner);
        Assert.Contains("AI_B2B_MATCHING_CONTRACT_REQUIRED", await Status(prodOwner, NeedPath(prod), new { tenantId = prod.Tenant }, HttpStatusCode.ServiceUnavailable));
    }

    private sealed class Clock : IClock { public DateTimeOffset UtcNow { get; set; } = new(2026, 10, 7, 12, 0, 0, TimeSpan.Zero); }
    private static readonly DateTimeOffset Now = new Clock().UtcNow;
    private sealed record Setup(Guid Owner, Guid Tenant, Guid Candidate, BusinessNeed Need, TradeOpportunity Opportunity);
    private static FoundationFactory Factory(bool fake = true, bool association = true) =>
        new(new Clock(), associationTestBoundary: association, verifiedMatching: fake);
    private static async Task<Setup> Seed(FoundationFactory f, string needVisibility = "ASSOCIATION_SCOPED", string opportunityVisibility = "INVITED_ONLY")
    {
        var owner = Guid.NewGuid(); var tenant = Guid.NewGuid(); var candidate = Guid.NewGuid();
        await Company(f, tenant, owner); await Company(f, tenant, candidate);
        var need = BusinessNeed.Create(owner, Guid.NewGuid(), new("Buy equipment", "Allowed need context", "BUY", needVisibility), [tenant], Now);
        need.Activate(0, Now);
        var opportunity = TradeOpportunity.Create(tenant, Guid.NewGuid(),
            new("Trade equipment", "Allowed opportunity context", "EXTERNAL_BUYER", "private-external-party-marker", opportunityVisibility),
            [new("CAPABILITY", "Export equipment", true)], Now);
        opportunity.Open(Now);
        await f.InspectAsync(async db => { db.BusinessNeeds.Add(need); db.TradeOpportunities.Add(opportunity); await db.SaveChangesAsync(); });
        return new(owner, tenant, candidate, need, opportunity);
    }
    private static async Task Company(FoundationFactory f, Guid tenant, Guid id, string status = "ACTIVE", string visibility = "PUBLIC", string membership = "ACTIVE")
    {
        await f.SendAsync(FoundationFactory.Company(id, "Company " + id, status: status, visibility: visibility));
        await f.SendAsync(FoundationFactory.Membership(tenant, id, status: membership));
    }
    private static HttpClient Client(FoundationFactory f, Guid company, Guid? tenant = null, string role = "BUSINESS_OWNER", bool permission = true)
    {
        var c = f.CreateClient();
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            FoundationFactory.Token(company, role: role, tenantId: tenant, staffPermission: permission));
        return c;
    }
    private static string NeedPath(Setup s) => $"/api/companies/{s.Owner}/b2b/needs/{s.Need.BusinessNeedId}/recommendations";
    private static string OpportunityPath(Setup s) => $"/api/tenants/{s.Tenant}/b2b/opportunities/{s.Opportunity.TradeOpportunityId}/recommendations";
    private static async Task<RecommendationsView> Recommend(HttpClient c, string path, object input)
    {
        using var r = await c.PostAsJsonAsync(path, input);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<RecommendationsView>())!;
    }
    private static async Task<string> Status(HttpClient c, string path, object input, HttpStatusCode status)
    {
        using var r = await c.PostAsJsonAsync(path, input); Assert.Equal(status, r.StatusCode);
        return await r.Content.ReadAsStringAsync();
    }
    private static AiMatchingResult Result(MatchingContext c, params AiCompanyRecommendation[] items) =>
        new(c.TenantId, c.Subject.SubjectType, c.Subject.SubjectId, items);

    private static async Task<string> Snapshot(FoundationFactory f)
    {
        string result = "";
        await f.InspectAsync(async db =>
        {
            int[] counts = [await db.Connections.CountAsync(), await db.ConnectionContexts.CountAsync(), await db.ConnectionHistories.CountAsync(),
                await db.BusinessIntroductions.CountAsync(), await db.OpportunityInvitations.CountAsync(), await db.SavedOpportunities.CountAsync(),
                await db.Meetings.CountAsync(), await db.MeetingParticipants.CountAsync(), await db.MeetingHistories.CountAsync(),
                await db.ConnectionOutcomes.CountAsync(), await db.OutcomeConfirmations.CountAsync(), await db.BusinessCards.CountAsync(),
                await db.BusinessNeeds.CountAsync(), await db.TradeOpportunities.CountAsync(), await db.Outbox.CountAsync(), await db.Inbox.CountAsync()];
            result = JsonSerializer.Serialize(new
            {
                counts,
                connections = await db.Connections.OrderBy(x => x.ConnectionId).Select(x => new { x.Status, x.Version }).ToArrayAsync(),
                needs = await db.BusinessNeeds.Select(x => new { x.Status, x.Version }).ToArrayAsync(),
                opportunities = await db.TradeOpportunities.Select(x => x.Status).ToArrayAsync()
            });
        });
        return result;
    }

}

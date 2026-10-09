using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BizConnect.B2BNetworking.API.Controllers;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Opportunities;
using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace BizConnect.B2BNetworking.IntegrationTests;

public sealed class OpportunityTests
{
    [Fact]
    public async Task TradeOpportunity_FullFlow_InvitationBookmarkAndVisibility()
    {
        await using var factory = Factory(); await factory.InitializeAsync();
        var tenant = Guid.NewGuid(); var company = Guid.NewGuid(); var other = Guid.NewGuid();
        await SeedAsync(factory, company, tenant); await SeedAsync(factory, other, tenant);
        using var admin = Manager(factory, tenant); using var viewer = Business(factory, company); using var owner = Business(factory, other);
        var opportunity = await CreateAsync(admin, tenant, Input() with { Requirements = [new("CAPABILITY", "CNC", true)] });
        Assert.Equal("DRAFT", opportunity.Status);
        await factory.InspectAsync(async db => Assert.NotEmpty(await db.TradeOpportunityRequirements.ToListAsync()));
        opportunity = await ReadAsync<TradeOpportunityView>(await ChangeAsync(admin, tenant, opportunity, "open"));
        Assert.Equal("OPEN", opportunity.Status);
        Assert.Equal(opportunity.TradeOpportunityId, Assert.Single((await viewer.GetFromJsonAsync<PagedResult<TradeOpportunityView>>(Route(tenant)))!.Items).TradeOpportunityId);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.GetAsync(Route(Guid.NewGuid()))).StatusCode);
        var invitedOnly = await OpenAsync(admin, tenant, Input("INVITED_ONLY"));
        Assert.Equal(HttpStatusCode.NotFound, (await viewer.GetAsync(Route(tenant) + "/" + invitedOnly.TradeOpportunityId)).StatusCode);
        factory.Authority.RefreshedCompanies.Clear();
        var invitation = await InviteAsync(admin, tenant, invitedOnly, company);
        var sent = await admin.GetFromJsonAsync<PagedResult<InvitationView>>(Route(tenant) + "/invitations?opportunityId=" + invitedOnly.TradeOpportunityId + "&status=PENDING&pageSize=1");
        Assert.Equal(invitation.OpportunityInvitationId, Assert.Single(sent!.Items).OpportunityInvitationId);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(Route(Guid.NewGuid()) + "/invitations")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.GetAsync(Route(tenant) + "/invitations")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync(Route(tenant) + "/invitations?status=INVALID")).StatusCode);
        Assert.Empty((await admin.GetFromJsonAsync<PagedResult<InvitationView>>(Route(tenant) + "/invitations?opportunityId=" + Guid.NewGuid()))!.Items);
        Assert.Contains(company, factory.Authority.RefreshedCompanies);
        Assert.Equal(HttpStatusCode.OK, (await viewer.GetAsync(Route(tenant) + "/" + invitedOnly.TradeOpportunityId)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync(Route(tenant) + "/" + invitedOnly.TradeOpportunityId)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync(Route(tenant) + "/" + invitedOnly.TradeOpportunityId + "/invitations", new InviteCompanyInput(company))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await RespondAsync(owner, other, invitation, "accept")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await RespondAsync(owner, company, invitation, "decline")).StatusCode);
        Assert.Equal("ACCEPTED", (await ReadAsync<InvitationView>(await RespondAsync(viewer, company, invitation, "accept"))).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await RespondAsync(viewer, company, invitation, "decline")).StatusCode);
        var declinedOpportunity = await OpenAsync(admin, tenant, Input("INVITED_ONLY"));
        var declined = await InviteAsync(admin, tenant, declinedOpportunity, company);
        Assert.Equal("DECLINED", (await ReadAsync<InvitationView>(await RespondAsync(viewer, company, declined, "decline"))).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await viewer.GetAsync(Route(tenant) + "/" + declinedOpportunity.TradeOpportunityId)).StatusCode);

        await SaveAsync(viewer, company, "TRADE_OPPORTUNITY", opportunity.TradeOpportunityId);
        var duplicate = await viewer.PostAsJsonAsync(Saved(company), new SavedOpportunityInput("TRADE_OPPORTUNITY", opportunity.TradeOpportunityId));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        var needResponse = await owner.PostAsJsonAsync($"/api/companies/{other}/b2b/needs",
            new BusinessNeedInput("Shared need", "Description", "BUY", "ASSOCIATION_SCOPED", AssociationScopeTenantIds: [tenant]));
        Assert.Equal(HttpStatusCode.Created, needResponse.StatusCode);
        var need = (await needResponse.Content.ReadFromJsonAsync<Application.BusinessNeeds.BusinessNeedView>())!;
        await ReadAsync<Application.BusinessNeeds.BusinessNeedView>(await owner.PostAsJsonAsync($"/api/companies/{other}/b2b/needs/{need.BusinessNeedId}/activate", new BusinessNeedVersionInput(need.Version)));
        await SaveAsync(viewer, company, "BUSINESS_NEED", need.BusinessNeedId);
        Assert.Equal(HttpStatusCode.Conflict, (await viewer.PostAsJsonAsync(Saved(company), new SavedOpportunityInput("BUSINESS_NEED", need.BusinessNeedId))).StatusCode);
        Assert.Equal(2, (await viewer.GetFromJsonAsync<PagedResult<SavedOpportunityView>>(Saved(company)))!.TotalCount);
        await factory.InspectAsync(async db =>
        {
            Assert.Empty(await db.Connections.ToListAsync());
            Assert.Equal(2, await db.SavedOpportunities.CountAsync());
            Assert.Equal(2, await db.OpportunityInvitations.CountAsync());
            Assert.Equal("OPEN", (await db.TradeOpportunities.SingleAsync(x => x.TradeOpportunityId == opportunity.TradeOpportunityId)).Status);
            Assert.DoesNotContain(db.Model.GetEntityTypes(), x => x.GetTableName() == "OpportunityInterest");
        });
    }


    private static TradeOpportunityInput Input(string visibility = "MEMBERS_ONLY") =>
        new("Opportunity title", "Sanitized public context", "EXTERNAL_BUYER", visibility);
    private static FoundationFactory Factory(TestClock? clock = null) => new(clock ?? new TestClock(), associationTestBoundary: true);
    private static string Route(Guid tenant) => $"/api/tenants/{tenant}/b2b/opportunities";
    private static string Invitations(Guid company) => $"/api/companies/{company}/b2b/opportunity-invitations";
    private static string Saved(Guid company) => $"/api/companies/{company}/b2b/saved-opportunities";
    private static HttpClient Business(FoundationFactory factory, Guid company)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", FoundationFactory.Token(company));
        return client;
    }
    private static HttpClient Manager(FoundationFactory factory, Guid tenant, bool staff = false, bool permission = true)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            FoundationFactory.Token(Guid.NewGuid(), role: staff ? "TEST_ASSOCIATION_STAFF" : "ASSOCIATION_ADMIN", tenantId: tenant, staffPermission: staff && permission));
        return client;
    }
    private static async Task SeedAsync(FoundationFactory factory, Guid company, Guid tenant)
    {
        await factory.SendAsync(FoundationFactory.Company(company)); await factory.SendAsync(FoundationFactory.Membership(tenant, company));
    }
    private static async Task<TradeOpportunityView> CreateAsync(HttpClient client, Guid tenant, TradeOpportunityInput input)
    {
        var response = await client.PostAsJsonAsync(Route(tenant), input);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TradeOpportunityView>())!;
    }
    private static async Task<TradeOpportunityView> OpenAsync(HttpClient client, Guid tenant, TradeOpportunityInput input)
    {
        var opportunity = await CreateAsync(client, tenant, input);
        return await ReadAsync<TradeOpportunityView>(await ChangeAsync(client, tenant, opportunity, "open"));
    }
    private static Task<HttpResponseMessage> ChangeAsync(HttpClient client, Guid tenant, TradeOpportunityView opportunity, string action) =>
        client.PostAsync(Route(tenant) + "/" + opportunity.TradeOpportunityId + "/" + action, null);
    private static async Task<InvitationView> InviteAsync(HttpClient client, Guid tenant, TradeOpportunityView opportunity, Guid company) =>
        await ReadAsync<InvitationView>(await client.PostAsJsonAsync(Route(tenant) + "/" + opportunity.TradeOpportunityId + "/invitations", new InviteCompanyInput(company)));
    private static Task<HttpResponseMessage> RespondAsync(HttpClient client, Guid company, InvitationView invitation, string response) =>
        client.PostAsync(Invitations(company) + "/" + invitation.OpportunityInvitationId + "/" + response, null);
    private static async Task<SavedOpportunityView> SaveAsync(HttpClient client, Guid company, string type, Guid objectId)
    {
        var response = await client.PostAsJsonAsync(Saved(company), new SavedOpportunityInput(type, objectId));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SavedOpportunityView>())!;
    }
    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }
    private sealed class TestClock : IClock
    {
        public DateTimeOffset Now { get; set; } = new(2026, 10, 7, 11, 0, 0, TimeSpan.Zero);
        public DateTimeOffset UtcNow => Now;
    }
}

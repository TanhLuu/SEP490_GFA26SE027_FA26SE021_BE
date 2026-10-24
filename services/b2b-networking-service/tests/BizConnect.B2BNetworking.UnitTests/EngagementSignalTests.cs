using BizConnect.B2BNetworking.Application.Insights;
using BizConnect.B2BNetworking.Domain;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests;

public sealed class EngagementSignalTests
{
    private static readonly DateTimeOffset Start = new(2026, 10, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset End = Start.AddDays(30);
    private static readonly Guid Company = Guid.NewGuid();
    private static readonly Guid Tenant = Guid.NewGuid();

    [Fact]
    public void PublicationTracksFirstActivationInUtcAndNeverRefreshesOnReactivation()
    {
        var post = Draft();
        Assert.Null(post.PublishedAt);
        post.Update(post.Details with { Title = "Updated draft" }, [Tenant], 0, Start.AddHours(1));
        Assert.Null(post.PublishedAt);
        var first = Start.AddHours(2).ToOffset(TimeSpan.FromHours(7));
        post.Activate(1, first, 30);
        Assert.Equal(Start.AddHours(2), post.PublishedAt);
        Assert.Equal(TimeSpan.Zero, post.PublishedAt!.Value.Offset);
        post.Pause(2, Start.AddDays(1));
        post.Activate(3, Start.AddDays(2), 30);
        Assert.Equal(Start.AddHours(2), post.PublishedAt);
        Assert.Single(Posts([post, post]));
        Assert.Empty(EngagementSignalQueries.PublishedPosts(new[] { post }.AsQueryable(), Tenant, Company,
            Start.AddDays(1), End));
    }

    [Fact]
    public void AddingTenantAfterFirstPublicationDoesNotRetroactivelyEarnThatTenantCredit()
    {
        var post = Published();
        var laterTenant = Guid.NewGuid();
        post.Update(post.Details, [Tenant, laterTenant], 1, Start.AddDays(2));
        Assert.Single(Posts([post]));
        Assert.Empty(EngagementSignalQueries.PublishedPosts(new[] { post }.AsQueryable(), laterTenant, Company, Start, End));
        post.Update(post.Details, [laterTenant], 2, Start.AddDays(3));
        post.Update(post.Details, [Tenant, laterTenant], 3, Start.AddDays(4));
        Assert.Empty(Posts([post]));
    }

    [Fact]
    public void DraftClosedWithoutPublicationNeverEarnsCredit()
    {
        var draft = Draft();
        draft.Close(0, Start.AddDays(1));
        Assert.Null(draft.PublishedAt);
        Assert.Empty(Posts([draft]));
    }

    [Fact]
    public void PublicationUsesFirstActivationNotDraftCreationAndHalfOpenWindow()
    {
        var publishedAtStart = Draft(created: Start.AddMonths(-2));
        publishedAtStart.Activate(0, Start, 30);
        var publishedAtEnd = Published(at: End);
        var tooOld = Draft(created: Start.AddDays(-2)); tooOld.Activate(0, Start.AddTicks(-1), 30);
        Assert.Equal(publishedAtStart.BusinessNeedId, Assert.Single(Posts([publishedAtStart, publishedAtEnd, tooOld])));
    }

    [Fact]
    public void PublicationDoesNotExposeOtherCompanyDraftsOrLegacyDirections()
    {
        var otherCompany = Published(company: Guid.NewGuid());
        var draft = Draft();
        var legacy = Published();
        typeof(BusinessNeed).GetProperty(nameof(BusinessNeed.NeedType))!.SetValue(legacy, "FIND_PARTNER");
        Assert.Empty(Posts([otherCompany, draft, legacy]));
        Assert.Equal(2, Posts([Published(type: "BUY"), Published(type: "SELL")]).Length);
    }

    [Fact]
    public void LaterPauseOrCloseDoesNotEraseHistoricalPublication()
    {
        var paused = Published(); paused.Pause(1, Start.AddDays(2));
        var closed = Published(); closed.Close(1, Start.AddDays(2));
        Assert.Equal(2, Posts([paused, closed]).Length);
    }

    [Fact]
    public void AcceptedConnectionsUseAcceptanceWindowBothSidesAndDistinctTenantContexts()
    {
        var partner = Guid.NewGuid();
        var incoming = Connection.Request(partner, Company, Start.AddDays(-2));
        incoming.Transition(Company, "CONNECTED", 0, Start);
        var outgoing = Connection.Request(Company, Guid.NewGuid(), Start);
        outgoing.Transition(outgoing.CompanyAId == Company ? outgoing.CompanyBId : outgoing.CompanyAId, "CONNECTED", 0, End);
        var contexts = new[] {
            ConnectionContext.Create(incoming.ConnectionId, Tenant, "DIRECT", null, Start),
            ConnectionContext.Create(incoming.ConnectionId, Tenant, "DIRECT", null, Start),
            ConnectionContext.Create(outgoing.ConnectionId, Tenant, "DIRECT", null, Start)
        };
        Assert.Equal(incoming.ConnectionId, Assert.Single(Connections([incoming, incoming, outgoing], contexts)));
        incoming.Transition(Company, "CLOSED", 1, Start.AddDays(2));
        Assert.Single(Connections([incoming], contexts));
    }

    [Fact]
    public void PendingWrongTenantAndUnrelatedConnectionsNeverEarnCredit()
    {
        var pending = Connection.Request(Company, Guid.NewGuid(), Start);
        var wrongTenant = Connection.Request(Company, Guid.NewGuid(), Start);
        wrongTenant.Transition(wrongTenant.CompanyAId == Company ? wrongTenant.CompanyBId : wrongTenant.CompanyAId, "CONNECTED", 0, Start);
        var unrelated = Connection.Request(Guid.NewGuid(), Guid.NewGuid(), Start);
        unrelated.Transition(unrelated.CompanyBId == unrelated.RequestedByCompanyId ? unrelated.CompanyAId : unrelated.CompanyBId,
            "CONNECTED", 0, Start);
        var contexts = new[] {
            ConnectionContext.Create(pending.ConnectionId, Tenant, "DIRECT", null, Start),
            ConnectionContext.Create(wrongTenant.ConnectionId, Guid.NewGuid(), "DIRECT", null, Start),
            ConnectionContext.Create(unrelated.ConnectionId, Tenant, "DIRECT", null, Start)
        };
        Assert.Empty(Connections([pending, wrongTenant, unrelated], contexts));
    }

    [Fact]
    public void FirstAcceptanceSurvivesBlockingAndReacceptanceButLaterTenantContextsDoNotEarnCredit()
    {
        var partner=Guid.NewGuid();var connection=Connection.Request(Company,partner,Start);
        connection.Transition(partner,"CONNECTED",0,Start.AddHours(1));
        var context=ConnectionContext.Create(connection.ConnectionId,Tenant,"DIRECT",null,Start);
        connection.Transition(Company,"BLOCKED",1,Start.AddHours(2));
        Assert.Single(Connections([connection],[context]));
        connection.Unblock(Company,2,Start.AddHours(3));
        connection.RequestAgain(Company,Start.AddHours(4),TimeSpan.Zero);
        connection.Transition(partner,"CONNECTED",4,Start.AddHours(5));
        Assert.Equal(Start.AddHours(1),connection.ConnectedAt);Assert.Single(Connections([connection],[context]));
        var later=ConnectionContext.Create(connection.ConnectionId,Tenant,"DIRECT",null,Start.AddHours(6));
        Assert.Empty(Connections([connection],[later]));
        Assert.Empty(EngagementSignalQueries.AcceptedConnections(new[]{connection}.AsQueryable(),new[]{context}.AsQueryable(),Tenant,Company,Start.AddHours(4),End));
    }

    private static BusinessNeed Draft(Guid? company = null,
        Guid? tenant = null, string type = "BUY", DateTimeOffset? created = null) =>
        BusinessNeed.Create(company ?? Company, Guid.NewGuid(), new("Post", "Description", type),
            [tenant ?? Tenant], created ?? Start);

    private static BusinessNeed Published(Guid? company = null,
        Guid? tenant = null, string type = "BUY", DateTimeOffset? at = null)
    {
        var post = Draft(company, tenant, type);
        post.Activate(0, at ?? Start, 30);
        return post;
    }

    private static Guid[] Posts(BusinessNeed[] posts) =>
        EngagementSignalQueries.PublishedPosts(posts.AsQueryable(), Tenant, Company, Start, End).ToArray();
    private static Guid[] Connections(Connection[] connections, ConnectionContext[] contexts) =>
        EngagementSignalQueries.AcceptedConnections(connections.AsQueryable(), contexts.AsQueryable(), Tenant, Company, Start, End).ToArray();
}

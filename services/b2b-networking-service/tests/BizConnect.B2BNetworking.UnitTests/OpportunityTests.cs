using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Opportunities;
using BizConnect.B2BNetworking.Domain;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests;

public sealed class OpportunityTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 7, 11, 0, 0, TimeSpan.Zero);
    private static TradeOpportunityDetails Details(string visibility = "MEMBERS_ONLY") =>
        new(" Title ", " Description ", "EXTERNAL_BUYER", "Public name", visibility, Now.AddHours(1));
    private static TradeOpportunity Opportunity() => TradeOpportunity.Create(Guid.NewGuid(), Guid.NewGuid(), Details(), [], Now);

    [Fact]
    public void Create_ValidatesCanonicalTypesBoundsAndFutureExpiry()
    {
        foreach (var source in TradeOpportunityPolicy.SourceTypes)
        {
            var opportunity = TradeOpportunity.Create(Guid.NewGuid(), Guid.NewGuid(), Details() with { SourceType = source }, [], Now);
            Assert.Equal("DRAFT", opportunity.Status); Assert.Equal("Title", opportunity.Title);
            Assert.Equal("Description", opportunity.Description); Assert.Empty(opportunity.Requirements);
        }
        foreach (var details in new[] { Details() with { SourceType = "UNKNOWN" }, Details("PUBLIC"),
            Details() with { ValidUntil = Now }, Details() with { Title = new string('x', 251) },
            Details() with { Description = new string('x', 20_001) },
            Details() with { ExternalPartyName = new string('x', 256) }, Details() with { Description = "text\0hidden" } })
            Assert.Throws<OpportunityRuleViolation>(() => TradeOpportunityPolicy.Validate(details, Now));
        Assert.Null(typeof(TradeOpportunity).GetProperty("Version"));
        Assert.Null(typeof(TradeOpportunity).GetProperty("ValidFrom"));
    }

    [Fact]
    public void AssociationAuthorization_DeniesWrongTenantOwnerAndMissingProductionCatalog()
    {
        var tenant = Guid.NewGuid();
        var actor = new Actor { AccountId = Guid.NewGuid(), TenantId = tenant };
        var access = new DeferredAssociationOpportunityAccess(actor);
        Assert.Equal(503, Assert.Throws<RequestFailure>(() => access.RequireManager(tenant)).Status);
        Assert.Equal(403, Assert.Throws<RequestFailure>(() => access.RequireManager(Guid.NewGuid())).Status);
        actor.Role = "BUSINESS_OWNER";
        Assert.Equal(403, Assert.Throws<RequestFailure>(() => access.RequireManager(tenant)).Status);
        actor.AccountId = null;
        Assert.Equal(401, Assert.Throws<RequestFailure>(() => access.RequireManager(tenant)).Status);
    }

    [Fact]
    public void Lifecycle_OpenCloseAndCancellationAreExplicitAndTerminal()
    {
        var opportunity = Opportunity();
        Assert.Throws<OpportunityRuleViolation>(() => opportunity.Close(Now));
        opportunity.Open(Now); opportunity.Close(Now);
        Assert.Equal("CLOSED", opportunity.Status);
        Assert.Throws<OpportunityRuleViolation>(() => opportunity.Open(Now));
        Assert.Throws<OpportunityRuleViolation>(() => opportunity.Update(Details(), [], Now));
        foreach (var opened in new[] { false, true })
        {
            var cancelled = Opportunity(); if (opened) cancelled.Open(Now);
            cancelled.Cancel(Now);
            Assert.Equal("CANCELLED", cancelled.Status);
            Assert.Throws<OpportunityRuleViolation>(() => cancelled.Cancel(Now));
        }
        var expired = Opportunity();
        typeof(TradeOpportunity).GetProperty(nameof(TradeOpportunity.Status))!.SetValue(expired, "EXPIRED");
        Assert.Throws<OpportunityRuleViolation>(() => expired.Open(Now));
        Assert.Throws<OpportunityRuleViolation>(() => expired.Update(Details(), [], Now));
    }

    [Fact]
    public void Requirements_NormalizeExactDuplicatesPreserveUnchangedIdsAndValidateBeforeMutation()
    {
        var first = new RequirementDetails("CAPABILITY", " CNC ", true);
        var opportunity = TradeOpportunity.Create(Guid.NewGuid(), Guid.NewGuid(), Details(), [first, first], Now);
        var id = Assert.Single(opportunity.Requirements).RequirementId;
        opportunity.Update(Details(), [first, new("INDUSTRY", "Engineering")], Now);
        Assert.Equal(id, opportunity.Requirements.Single(x => x.RequirementType == "CAPABILITY").RequirementId);
        var snapshot = opportunity.Requirements.Select(x => x.RequirementId).ToArray();
        Assert.Throws<OpportunityRuleViolation>(() => opportunity.Update(Details() with { Title = "Wrong" },
            [new("UNKNOWN", "Invalid")], Now));
        Assert.Equal("Title", opportunity.Title); Assert.Equal(snapshot, opportunity.Requirements.Select(x => x.RequirementId));
        Assert.Throws<OpportunityRuleViolation>(() => TradeOpportunityPolicy.Requirements([new("OTHER", " ")]));
        Assert.Equal(5, TradeOpportunityPolicy.RequirementTypes.Count);
    }

    [Fact]
    public void MembersOnly_RequiresActiveCompanyMembershipAndSameTenant()
    {
        Assert.True(Visible("MEMBERS_ONLY"));
        Assert.False(TradeOpportunityPolicy.CanDiscover("OPEN", "MEMBERS_ONLY", null, Now, false, true, true, null));
        Assert.False(TradeOpportunityPolicy.CanDiscover("OPEN", "MEMBERS_ONLY", null, Now, true, true, false, null));
        Assert.False(TradeOpportunityPolicy.CanDiscover("OPEN", "MEMBERS_ONLY", null, Now, true, false, true, null));
        Assert.False(TradeOpportunityPolicy.CanDiscover("DRAFT", "MEMBERS_ONLY", null, Now, true, true, true, null));
        Assert.False(TradeOpportunityPolicy.IsAvailable("OPEN", Now, Now));
    }

    [Fact]
    public void InvitedOnly_RequiresPendingOrAcceptedInvitation()
    {
        foreach (var status in new[] { "PENDING", "ACCEPTED" }) Assert.True(Visible("INVITED_ONLY", status));
        foreach (var status in new string?[] { null, "DECLINED", "CANCELLED", "EXPIRED", "UNKNOWN" })
            Assert.False(Visible("INVITED_ONLY", status));
        Assert.False(TradeOpportunityPolicy.CanDiscover("OPEN", "INVITED_ONLY", Now, Now, true, true, true, "PENDING"));
    }

    [Fact]
    public void Invitation_OnlyInvitedCompanyCanRespondAndPendingStateIsRequired()
    {
        var company = Guid.NewGuid();
        foreach (var accept in new[] { true, false })
        {
            var invitation = OpportunityInvitation.Create(Guid.NewGuid(), company, Guid.NewGuid(), Now);
            Assert.Throws<OpportunityRuleViolation>(() => invitation.Respond(Guid.NewGuid(), accept, Now));
            invitation.Respond(company, accept, Now);
            Assert.Equal(accept ? "ACCEPTED" : "DECLINED", invitation.Status);
            Assert.Equal(Now, invitation.RespondedAt);
            Assert.True(Assert.Throws<OpportunityRuleViolation>(() => invitation.Cancel()).Conflict);
            Assert.True(Assert.Throws<OpportunityRuleViolation>(() => invitation.Respond(company, accept, Now)).Conflict);
        }
        var cancelled = OpportunityInvitation.Create(Guid.NewGuid(), company, Guid.NewGuid(), Now);
        cancelled.Cancel(); Assert.Equal("CANCELLED", cancelled.Status); Assert.Null(cancelled.RespondedAt);
    }

    [Fact]
    public void Bookmark_HasOnlyCanonicalObjectsAndCannotGrantVisibilityOrInterest()
    {
        var bookmark = SavedOpportunity.Create(Guid.NewGuid(), Guid.NewGuid(), "TRADE_OPPORTUNITY", Guid.NewGuid(), Now);
        Assert.Equal("TRADE_OPPORTUNITY", bookmark.ObjectType);
        Assert.False(Visible("INVITED_ONLY", "DECLINED"));
        Assert.False(BusinessNeedPolicy.CanDiscover("ACTIVE", "PRIVATE", true, true, true, true, null, null, Now));
        Assert.Throws<OpportunityRuleViolation>(() => SavedOpportunity.Create(Guid.NewGuid(), Guid.NewGuid(), "COMPANY", Guid.NewGuid(), Now));
        Assert.Throws<OpportunityRuleViolation>(() => SavedOpportunity.Create(Guid.NewGuid(), Guid.NewGuid(), "BUSINESS_NEED", Guid.Empty, Now));
        Assert.Null(typeof(SavedOpportunity).GetProperty("Interest"));
        Assert.Equal(new[] { "BUSINESS_NEED", "TRADE_OPPORTUNITY" }, TradeOpportunityPolicy.SavedObjectTypes.Order());
    }
    private static bool Visible(string visibility, string? invitation = null) =>
        TradeOpportunityPolicy.CanDiscover("OPEN", visibility, null, Now, true, true, true, invitation);
    private sealed class Actor : ICurrentActor
    {
        public Guid? AccountId { get; set; }
        public string? Role { get; set; } = "ASSOCIATION_ADMIN";
        public string? ScopeType => "TENANT";
        public Guid? TenantId { get; set; }
        public Guid? CompanyId => null;
        public IReadOnlySet<string> Permissions { get; } = new HashSet<string>();
    }
}

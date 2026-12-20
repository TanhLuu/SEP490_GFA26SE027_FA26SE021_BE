using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.SendBusinessIntroduction;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Networking.Commands.SendBusinessIntroduction;

/// <summary>
/// An association member with the member-referral entitlement introduces two other companies. The handler requires
/// an owning actor, a tenant, enabled entitlement, an eligible introducer, an association-eligible pair and
/// discoverable linked objects, then records the introduction and its event.
/// </summary>
[Trait("Scope", "Core")]
public sealed class SendBusinessIntroductionCommandHandlerTests
{
    private sealed class Referral(bool enabled = true) : IMemberReferralFeatureGate
    {
        public int Calls { get; private set; }

        public Task RequireEnabledAsync(Guid tenant, Guid company, CancellationToken ct)
        {
            Calls++;
            return enabled ? Task.CompletedTask : throw new RequestFailure(403, "MEMBER_REFERRAL_DISABLED");
        }
    }

    private readonly NetworkWorld _w = new();
    private readonly Guid _introducer = Guid.NewGuid();

    private SendBusinessIntroductionCommandHandler Handler(Referral referral, TestActor? actor = null) =>
        new(actor ?? _w.Actor, referral, _w.Networking, new ConnectionContextValidator(_w.Needs, _w.Networking),
            _w.Work, _w.Clock, _w.Actions());

    private Task<IntroductionView> Send(Guid? from = null, Guid? to = null, Guid? need = null, Guid? tenant = null,
        Referral? referral = null, Guid? introducer = null)
    {
        var company = introducer ?? _introducer;
        _w.ActAs(company);
        return Handler(referral ?? new Referral())
            .Handle(new SendBusinessIntroductionCommand(company, tenant ?? _w.Tenant, from ?? _w.A, to ?? _w.B, need,
                "Hai bên cùng ngành bao bì"), default);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task MemberIntroducesTwoCompanies()
    {
        var view = await Send();

        Assert.Equal((_w.A, _w.B, "SENT"), (view.FromCompanyId, view.ToCompanyId, view.Status));
        var introduction = Assert.Single(_w.Networking.Introductions);
        Assert.Equal((_introducer, (Guid?)null, "Hai bên cùng ngành bao bì", TestData.T0),
            (introduction.IntroducerId, introduction.BusinessNeedId, introduction.Message, introduction.CreatedAt));
        Assert.Contains("BizConnect.B2BNetworking.BusinessIntroductionSent.v1", _w.Outbox.Types);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task DisabledReferralEntitlementStopsBeforeTransaction()
    {
        var referral = new Referral(false);

        await Expect.Failure(() => Send(referral: referral), "MEMBER_REFERRAL_DISABLED", 403);

        Assert.Equal(1, referral.Calls);
        Assert.Empty(_w.Networking.Introductions);
        Assert.Empty(_w.Outbox.Messages);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task CompaniesOutsideAssociationCannotBeIntroduced()
    {
        _w.Needs.ScopesEligible = false;

        await Expect.Failure(() => Send(), "SAME_TENANT_MEMBERSHIP_REQUIRED", 403);

        Assert.Empty(_w.Networking.Introductions);
        Assert.Empty(_w.Outbox.Messages);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task LinkedNeedMustBeDiscoverable()
    {
        var needId = Guid.NewGuid();

        await Expect.Failure(() => Send(need: needId), "INTRODUCTION_CONTEXT_NOT_VISIBLE", 404);

        Assert.Empty(_w.Networking.Introductions);
        Assert.Empty(_w.Outbox.Messages);
    }
}

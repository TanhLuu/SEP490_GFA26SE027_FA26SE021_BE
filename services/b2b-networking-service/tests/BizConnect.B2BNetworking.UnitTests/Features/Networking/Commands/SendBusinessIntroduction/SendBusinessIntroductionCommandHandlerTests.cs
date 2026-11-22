using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.SendBusinessIntroduction;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Networking.Commands.SendBusinessIntroduction;

public sealed class SendBusinessIntroductionCommandHandlerTests
{
    private sealed class Referral(bool enabled = true) : IMemberReferralFeatureGate
    {
        public Task RequireEnabledAsync(Guid tenant, Guid company, CancellationToken ct) =>
            enabled ? Task.CompletedTask : throw new RequestFailure(403, "MEMBER_REFERRAL_DISABLED");
    }

    private readonly NetworkWorld _w = new();
    private readonly Guid _introducer = Guid.NewGuid();

    public SendBusinessIntroductionCommandHandlerTests() => _w.ActAs(_introducer);

    private Task<IntroductionView> Send(Guid? tenant = null, bool enabled = true) =>
        new SendBusinessIntroductionCommandHandler(_w.Actor, new Referral(enabled), _w.Networking, new ConnectionContextValidator(_w.Needs, _w.Networking), _w.Work, _w.Clock, _w.Actions())
            .Handle(new(_introducer, tenant ?? _w.Tenant, _w.A, _w.B, null, "Hai bên cùng ngành bao bì"), default);

    [Fact]
    public async Task MemberIntroducesTwoCompanies()
    {
        var view = await Send();

        Assert.Equal((_w.A, _w.B, "SENT"), (view.FromCompanyId, view.ToCompanyId, view.Status));
        Assert.Single(_w.Networking.Introductions);
        Assert.Single(_w.Outbox.Messages);
    }

    [Fact]
    public async Task CompaniesOutsideAssociationCannotBeIntroduced()
    {
        _w.Needs.ScopesEligible = false;

        await Expect.Failure(() => Send(), "SAME_TENANT_MEMBERSHIP_REQUIRED");
        Assert.Empty(_w.Networking.Introductions);
    }

    [Fact]
    public Task PackageWithoutReferralsIsRefused() => Expect.Failure(() => Send(enabled: false), "MEMBER_REFERRAL_DISABLED");

    [Fact]
    public Task AssociationIsRequired() => Expect.Failure(() => Send(Guid.Empty), "INVALID_TENANT");
}

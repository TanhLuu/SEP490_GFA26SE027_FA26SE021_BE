using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.MemberProfiles;
using BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberGet;

namespace BizConnect.CompanyMembership.UnitTests.Features.MemberProfiles.Queries;

// FN-030-01 View member list, profile and history (AA)
public sealed class MemberGetTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private readonly FakeDocuments _files=new();
    private MemberProfileActions Actions() => new(_store,_actor,new FakeProjections(_store),_files);

    [Fact, UnitCase("FN-030-01", "UTCID01", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN030_01_UTCID01_ReturnsMemberCompanyAndApprovedRegistration()
    {
        var registration = TestData.ApprovedBusiness(_store);
        var member = TestData.Member(_store);
        var owners = new FakeProjections(_store);
        owners.Owners[TestData.CompanyId] = new(TestData.CompanyId, TestData.AccountId, "owner@example.com", "An Nguyen");

        var result = await new MemberGetQueryHandler(Actions(), _store, owners).Handle(new(TestData.TenantId, member.MembershipId), default);

        Assert.Equal(TestData.CompanyId, result.Company.CompanyId);
        Assert.Equal("An Nguyen", Assert.Single(result.Accounts).DisplayName);
        Assert.Equal(registration.RegistrationId, result.Registration!.RegistrationId);
        Assert.Equal(0, _store.Saves);
    }

    [Fact, UnitCase("FN-030-01", "UTCID02", "A", Pre = "Member belongs to another association", Input = "Valid request",
        Return = "No profile or owner lookup", Exception = "BusinessException:404")]
    public async Task FN030_01_UTCID02_MembershipFromAnotherAssociationIsHidden()
    {
        TestData.ApprovedBusiness(_store);
        var member = TestData.Member(_store);
        member.TenantId = Guid.NewGuid();
        var owners = new FakeProjections(_store);

        await Expect.Failure(() => new MemberGetQueryHandler(Actions(), _store, owners).Handle(new(TestData.TenantId, member.MembershipId), default), "MEMBERSHIP_NOT_FOUND", status: 404);
        Assert.Empty(owners.OwnerCalls);
    }
}

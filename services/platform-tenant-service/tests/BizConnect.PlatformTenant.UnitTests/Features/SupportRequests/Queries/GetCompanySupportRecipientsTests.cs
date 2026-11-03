using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetCompanySupportRecipients;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Queries;

// FN-018-01 Send a request to the correct handling party
public sealed class GetCompanySupportRecipientsTests
{
    private readonly FakeSupportStore _store = new();
    private readonly TestAccount _actor = new();
    private readonly SupportRequest _request;
    public GetCompanySupportRecipientsTests()
    {
        _actor.IsSuperAdmin = false; _actor.Roles = ["BUSINESS_OWNER"];
        _request = SupportRequestRules.CreateForCompany(TestData.CompanyId, TestData.AccountId, "Question", "Please assist", TestData.Now);
        _store.Requests.Add(_request);
    }

    [Fact, UnitCase("FN-018-01", "UTCID06", "N", Pre = "Company has one active association relationship", Input = "Support recipient query",
        Return = "Only eligible association", Exception = "None")]
    public async Task FN018_01_UTCID06_ListsOnlyRelatedAssociations()
    {
        var result = await new GetCompanySupportRecipientsQueryHandler(_actor, _store, _store).Handle(new(TestData.CompanyId), default);

        Assert.Equal(TestData.TenantId, Assert.Single(result).TenantId);
    }
}

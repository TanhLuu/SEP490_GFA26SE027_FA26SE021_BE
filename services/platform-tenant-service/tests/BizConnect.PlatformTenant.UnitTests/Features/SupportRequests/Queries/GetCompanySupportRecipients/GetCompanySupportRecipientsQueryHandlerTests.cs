using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetCompanySupportRecipients;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Queries.GetCompanySupportRecipients;

/// <summary>
/// Only associations related to the company may receive its support request.
/// </summary>
[Trait("Scope", "Core")]
public sealed class GetCompanySupportRecipientsQueryHandlerTests
{
    private readonly FakeSupportStore _store = new();
    private readonly TestAccount _actor = new();
    private readonly SupportRequest _request;
    public GetCompanySupportRecipientsQueryHandlerTests()
    {
        _actor.IsSuperAdmin = false; _actor.Roles = ["BUSINESS_OWNER"];
        _request = SupportRequestRules.CreateForCompany(TestData.CompanyId, TestData.AccountId, "Question", "Please assist", TestData.Now);
        _store.Requests.Add(_request);
    }

    [Fact]
    public async Task ListsOnlyRelatedAssociations()
    {
        var result = await new GetCompanySupportRecipientsQueryHandler(_actor, _store, _store).Handle(new(TestData.CompanyId), default);

        Assert.Equal(TestData.TenantId, Assert.Single(result).TenantId);
    }
}

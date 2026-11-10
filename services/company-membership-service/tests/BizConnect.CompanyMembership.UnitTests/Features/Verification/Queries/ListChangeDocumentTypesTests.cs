using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Verification.Queries.ListChangeDocumentTypes;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Queries;

// FN-022-03 Supplement, withdraw or cancel a case
public sealed class ListChangeDocumentTypesTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();

    [Fact, UnitCase("FN-022-03", "UTCID13", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN022_03_UTCID13_ReturnsOnlyActiveBusinessTypes()
    {
        _store.Seed(TestData.DocumentType());
        var hidden = TestData.DocumentType("ASSOCIATION");
        hidden.ForBusiness = false;
        _store.Seed(hidden);

        var result = await new ListChangeDocumentTypesQueryHandler(_store, _actor).Handle(new(TestData.CompanyId), default);

        Assert.Equal("ESTABLISHMENT", Assert.Single(result).Code);
        Assert.Equal(0, _store.Saves);
    }
}

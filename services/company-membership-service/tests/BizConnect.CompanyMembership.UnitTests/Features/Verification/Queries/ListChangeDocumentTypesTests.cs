using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Verification.Queries.ListChangeDocumentTypes;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Queries;

// FN-022-03 Supplement, withdraw or cancel a dossier by status
public sealed class ListChangeDocumentTypesTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();

    [Fact, UnitCase("FN-022-03", "UTCID05", "N", Pre = "Document types: one for business, one association-only", Input = "List document types for change requests",
        Return = "Only the business type ESTABLISHMENT", Exception = "None")]
    public async Task FN022_03_UTCID05_ReturnsOnlyActiveBusinessTypes()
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

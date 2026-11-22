using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Verification.Queries.ListChangeDocumentTypes;

namespace BizConnect.CompanyMembership.UnitTests.Features.Verification.Queries.ListChangeDocumentTypes;

public sealed class ListChangeDocumentTypesQueryHandlerTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();

    [Fact]
    public async Task ReturnsOnlyActiveBusinessTypes()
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

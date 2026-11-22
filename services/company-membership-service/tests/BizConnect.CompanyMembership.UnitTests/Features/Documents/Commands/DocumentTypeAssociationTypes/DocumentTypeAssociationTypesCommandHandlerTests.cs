using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeAssociationTypes;

namespace BizConnect.CompanyMembership.UnitTests.Features.Documents.Commands.DocumentTypeAssociationTypes;

public sealed class DocumentTypeAssociationTypesCommandHandlerTests
{
    private readonly FakeCompanyStore _store = new();

    [Fact]
    public async Task ReturnsOnlyActiveAssociationTypesRequiredFirst()
    {
        _store.Seed(TestData.DocumentType());
        var required = TestData.DocumentType("REQUIRED");
        required.Name = "Required";
        required.RequiredForAssociation = true;
        _store.Seed(required);
        var hidden = TestData.DocumentType("BUSINESS");
        hidden.ForAssociation = false;
        _store.Seed(hidden);

        var result = await new DocumentTypeAssociationTypesCommandHandler(_store).Handle(new(), default);

        Assert.Equal(new[] { "REQUIRED", "ESTABLISHMENT" }, result.Select(r => r.Code));
        Assert.True(result[0].Required);
        Assert.Equal(0, _store.Saves);
    }
}

using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeAssociationTypes;

namespace BizConnect.CompanyMembership.UnitTests.Features.Documents.Commands;

// FN-024-01 Look up, create and edit document types
public sealed class DocumentTypeAssociationTypesTests
{
    private readonly FakeCompanyStore _store = new();

    [Fact, UnitCase("FN-024-01", "UTCID01", "N", Pre = "Document types: optional, required, business-only", Input = "List association document types",
        Return = "Only association types, required first", Exception = "None")]
    public async Task FN024_01_UTCID01_ReturnsOnlyActiveAssociationTypesRequiredFirst()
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

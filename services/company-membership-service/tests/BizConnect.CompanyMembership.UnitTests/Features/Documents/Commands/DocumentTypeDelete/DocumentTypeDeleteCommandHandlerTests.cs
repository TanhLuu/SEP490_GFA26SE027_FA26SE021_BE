using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeDelete;

namespace BizConnect.CompanyMembership.UnitTests.Features.Documents.Commands.DocumentTypeDelete;

public sealed class DocumentTypeDeleteCommandHandlerTests
{
    private readonly FakeCompanyStore _store = new();
    private readonly TestActor _actor = new();
    private DocumentTypeCatalogActions Actions() => new(_store,_actor,_store);

    private Task Delete(RegistrationDocumentType row) =>
        new DocumentTypeDeleteCommandHandler(Actions(), _store, _actor, _store).Handle(new(row.DocumentTypeId, new VersionCommand { Version = row.Version }), default);

    [Fact]
    public async Task DeletesUnusedOptionalType()
    {
        var row = _store.Seed(TestData.DocumentType());

        await Delete(row);

        Assert.Empty(_store.Rows<RegistrationDocumentType>());
        Assert.Single(_store.Removed);
        Assert.Equal(1, _store.Saves);
    }

}

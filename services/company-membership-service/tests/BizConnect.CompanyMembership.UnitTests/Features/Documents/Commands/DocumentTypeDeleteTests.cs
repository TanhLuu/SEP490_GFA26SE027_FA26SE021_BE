using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeDelete;

namespace BizConnect.CompanyMembership.UnitTests.Features.Documents.Commands;

// FN-024-02 Delete a document type conditionally
public sealed class DocumentTypeDeleteTests
{
    private readonly FakeCompanyStore _store = new();
    private readonly TestActor _actor = new();
    private DocumentTypeCatalogActions Actions() => new(_store,_actor,_store);

    private Task Delete(RegistrationDocumentType row) =>
        new DocumentTypeDeleteCommandHandler(Actions(), _store, _actor, _store).Handle(new(row.DocumentTypeId, new VersionCommand { Version = row.Version }), default);

    [Fact, UnitCase("FN-024-02", "UTCID01", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN024_02_UTCID01_DeletesUnusedOptionalType()
    {
        var row = _store.Seed(TestData.DocumentType());

        await Delete(row);

        Assert.Empty(_store.Rows<RegistrationDocumentType>());
        Assert.Single(_store.Removed);
        Assert.Equal(1, _store.Saves);
    }

    [Fact, UnitCase("FN-024-02", "UTCID02", "A", Pre = "Type required by associations", Input = "Valid request",
        Return = "Type retained", Exception = "BusinessException:409")]
    public async Task FN024_02_UTCID02_RequiredTypeIsProtected()
    {
        var row = _store.Seed(TestData.DocumentType());
        row.RequiredForAssociation = true;

        await Expect.Failure(() => Delete(row), "REQUIRED_DOCUMENT_TYPE_PROTECTED");
        Assert.Single(_store.Rows<RegistrationDocumentType>());
        Assert.Empty(_store.Removed);
    }

    [Fact, UnitCase("FN-024-02", "UTCID03", "A", Pre = "A registration document uses this type", Input = "Valid request",
        Return = "Type retained", Exception = "BusinessException:409")]
    public async Task FN024_02_UTCID03_UsedTypeCannotBeDeleted()
    {
        var row = _store.Seed(TestData.DocumentType());
        _store.Seed(new BusinessRegistrationDocument { DocumentId = Guid.NewGuid(), RegistrationId = Guid.NewGuid(), DocumentType = row.Code });

        await Expect.Failure(() => Delete(row), "DOCUMENT_TYPE_IN_USE");
        Assert.Empty(_store.Removed);
        Assert.Equal(0, _store.Saves);
    }
}

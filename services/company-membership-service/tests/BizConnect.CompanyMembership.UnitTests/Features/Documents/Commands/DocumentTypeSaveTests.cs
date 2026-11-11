using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeSave;

namespace BizConnect.CompanyMembership.UnitTests.Features.Documents.Commands;

// FN-024-01 Look up, create and edit document types
public sealed class DocumentTypeSaveTests
{
    private readonly FakeCompanyStore _store = new();
    private readonly TestActor _actor = new();
    private DocumentTypeCatalogActions Actions() => new(_store,_actor,_store);

    private Task<RegistrationDocumentTypeView> Save(Guid? id = null, long? version = null, bool required = false, ActiveStatus status = ActiveStatus.ACTIVE) =>
        new DocumentTypeSaveCommandHandler(Actions(), _store, _actor).Handle(new(id, new() { Name = "Establishment decision", Status = status, IsRequired = required, Version = version }), default);

    [Fact, UnitCase("FN-024-01", "UTCID02", "N", Pre = "SA manages document types", Input = "Create 'Establishment decision'",
        Return = "Type created with a server code DOC_…", Exception = "None")]
    public async Task FN024_01_UTCID02_CreatesTypeWithServerGeneratedCode()
    {
        var result = await Save();

        Assert.StartsWith("DOC_", result.Code);
        Assert.Equal("Establishment decision", result.Name);
        Assert.Single(_store.Added);
        Assert.Equal(1, _store.Saves);
    }

    [Fact, UnitCase("FN-024-01", "UTCID03", "A", Pre = "Required business document type", Input = "Deactivate type",
        Return = "Active type retained", Exception = "BusinessException:409")]
    public async Task FN024_01_UTCID03_RequiredTypeCannotBeDeactivated()
    {
        var row = _store.Seed(TestData.DocumentType());
        row.IsRequired = true;

        await Expect.Failure(() => Save(row.DocumentTypeId, row.Version, true, ActiveStatus.INACTIVE), "REQUIRED_DOCUMENT_TYPE_MUST_BE_ACTIVE");
        Assert.Equal(ActiveStatus.ACTIVE, _store.Rows<RegistrationDocumentType>().Single().Status);
        Assert.Equal(0, _store.Saves);
    }

    [Fact, UnitCase("FN-024-01", "UTCID05", "B", Pre = "Document type name may be at most 200 characters", Input = "Name of 201 characters",
        Return = "No document type", Exception = "BusinessException:400 INVALID_DOCUMENT_TYPE")]
    public async Task FN024_01_UTCID05_NameLongerThan200IsRejected()
    {
        await Expect.Failure(() => new DocumentTypeSaveCommandHandler(Actions(), _store, _actor).Handle(new(null, new() { Name = new string('a', 201), Status = ActiveStatus.ACTIVE }), default), "INVALID_DOCUMENT_TYPE");
        Assert.Empty(_store.Added);
    }
}

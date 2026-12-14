using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeSave;

namespace BizConnect.CompanyMembership.UnitTests.Features.Documents.Commands.DocumentTypeSave;

public sealed class DocumentTypeSaveCommandHandlerTests
{
    private readonly FakeCompanyStore _store = new();
    private readonly TestActor _actor = new();
    private DocumentTypeCatalogActions Actions() => new(_store,_actor,_store);

    private Task<RegistrationDocumentTypeView> Save(Guid? id = null, long? version = null, bool required = false, ActiveStatus status = ActiveStatus.ACTIVE) =>
        new DocumentTypeSaveCommandHandler(Actions(), _store, _actor).Handle(new(id, new() { Name = "Establishment decision", Status = status, IsRequired = required, Version = version }), default);

    [Fact]
    public async Task CreatesTypeWithServerGeneratedCode()
    {
        var result = await Save();

        Assert.StartsWith("DOC_", result.Code);
        Assert.Equal("Establishment decision", result.Name);
        Assert.Single(_store.Added);
        Assert.Equal(1, _store.Saves);
    }

    [Fact]
    public async Task TypeAnOpenRequestAsksForCannotBeStopped()
    {
        var row = _store.Seed(TestData.DocumentType());
        _store.Seed(new CompanyVerificationCase { CaseId = Guid.NewGuid(), CompanyId = TestData.CompanyId, Kind = VerificationCaseKind.REVERIFICATION,
            Status = VerificationCaseStatus.AWAITING_OWNER, RequestedDocumentTypes = ["ESTABLISHMENT"], CreatedAt = TestData.Now, UpdatedAt = TestData.Now });

        await Expect.Failure(() => Save(row.DocumentTypeId, row.Version, status: ActiveStatus.INACTIVE), "DOCUMENT_TYPE_REQUESTED");
        Assert.Equal(ActiveStatus.ACTIVE, _store.Rows<RegistrationDocumentType>().Single().Status);
    }

    [Fact]
    public async Task TypeOnlyClosedRequestsAskedForCanBeStopped()
    {
        var row = _store.Seed(TestData.DocumentType());
        _store.Seed(new CompanyVerificationCase { CaseId = Guid.NewGuid(), CompanyId = TestData.CompanyId, Kind = VerificationCaseKind.REVERIFICATION,
            Status = VerificationCaseStatus.APPROVED, RequestedDocumentTypes = ["ESTABLISHMENT"], CreatedAt = TestData.Now, UpdatedAt = TestData.Now });

        Assert.Equal(ActiveStatus.INACTIVE, (await Save(row.DocumentTypeId, row.Version, status: ActiveStatus.INACTIVE)).Status);
    }

    [Fact]
    public async Task RequiredTypeCannotBeDeactivated()
    {
        var row = _store.Seed(TestData.DocumentType());
        row.IsRequired = true;

        await Expect.Failure(() => Save(row.DocumentTypeId, row.Version, true, ActiveStatus.INACTIVE), "REQUIRED_DOCUMENT_TYPE_MUST_BE_ACTIVE");
        Assert.Equal(ActiveStatus.ACTIVE, _store.Rows<RegistrationDocumentType>().Single().Status);
        Assert.Equal(0, _store.Saves);
    }

    [Fact]
    public async Task NameLongerThan200IsRejected()
    {
        await Expect.Failure(() => new DocumentTypeSaveCommandHandler(Actions(), _store, _actor).Handle(new(null, new() { Name = new string('a', 201), Status = ActiveStatus.ACTIVE }), default), "INVALID_DOCUMENT_TYPE");
        Assert.Empty(_store.Added);
    }
}

using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeDelete;

namespace BizConnect.CompanyMembership.UnitTests.Features.Documents.Commands.DocumentTypeDelete;

/// <summary>
/// A document type can be deleted only when it is optional and unused by any stored or requested document.
/// </summary>
[Trait("Scope", "Core")]
public sealed class DocumentTypeDeleteCommandHandlerTests
{
    private readonly FakeCompanyStore _store = new();
    private readonly TestActor _actor = new();
    private DocumentTypeCatalogActions Actions() => new(_store, _actor, _store);

    private Task Delete(RegistrationDocumentType row) =>
        new DocumentTypeDeleteCommandHandler(Actions(), _store, _actor, _store).Handle(new(row.DocumentTypeId, new VersionCommand { Version = row.Version }), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task DeletesUnusedOptionalType()
    {
        var row = _store.Seed(TestData.DocumentType());

        await Delete(row);

        Assert.Empty(_store.Rows<RegistrationDocumentType>());
        Assert.Single(_store.Removed);
        Assert.Equal(1, _store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task TypeAnOpenRequestAsksForIsKept()
    {
        var row = _store.Seed(TestData.DocumentType());
        _store.Seed(new CompanyVerificationCase
        {
            CaseId = Guid.NewGuid(),
            CompanyId = TestData.CompanyId,
            Kind = VerificationCaseKind.REVERIFICATION,
            Status = VerificationCaseStatus.SUBMITTED,
            RequestedDocumentTypes = ["ESTABLISHMENT"],
            CreatedAt = TestData.Now,
            UpdatedAt = TestData.Now
        });

        await Expect.Failure(() => Delete(row), "DOCUMENT_TYPE_REQUESTED");
        Assert.Single(_store.Rows<RegistrationDocumentType>());
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task RequiredTypeIsProtected()
    {
        var row = _store.Seed(TestData.DocumentType());
        row.IsRequired = true;

        await Expect.Failure(() => Delete(row), "REQUIRED_DOCUMENT_TYPE_PROTECTED", 409);
        Assert.Single(_store.Rows<RegistrationDocumentType>());
        Assert.Equal(0, _store.Saves);
    }
}

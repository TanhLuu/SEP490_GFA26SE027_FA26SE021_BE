using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Documents.Queries.DocumentTypeList;
using BizConnect.CompanyMembership.Application.Features.Documents;

namespace BizConnect.CompanyMembership.UnitTests.Features.Documents.Queries;

// FN-024-01 Look up, create and edit document types
public sealed class DocumentTypeListTests
{
    private readonly FakeCompanyStore _store = new();
    private readonly TestActor _actor = new();

    private Task<MembershipPage<RegistrationDocumentTypeView>> Read(DocumentTypeListQuery request, CancellationToken ct = default) =>
        new DocumentTypeListQueryHandler(_actor, _store).Handle(request, ct);

    [Fact, UnitCase("FN-024-01", "UTCID05", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN024_01_UTCID05_FiltersTypesByAudience()
    {
        _store.Seed(TestData.DocumentType());
        var hidden = TestData.DocumentType("BUSINESS");
        hidden.ForAssociation = false;
        _store.Seed(hidden);

        var result = await Read(new(null, ActiveStatus.ACTIVE, 1, 10, "ASSOCIATION"));

        Assert.Equal((1, "ESTABLISHMENT"), (result.Total, Assert.Single(result.Items).Code));
        Assert.Equal(0, _store.Saves);
    }

    [Fact, UnitCase("FN-024-01", "UTCID06", "B", Pre = "Valid stored state", Input = "Unknown audience",
        Return = "No read", Exception = "BusinessException:400")]
    public async Task FN024_01_UTCID06_UnknownAudienceIsRejected()
    {
        await Expect.Failure(() => Read(new(null, null, 1, 10, "OTHER")), "INVALID_DOCUMENT_AUDIENCE");
        Assert.Equal(0, _store.Reads);
    }
}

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

    [Fact, UnitCase("FN-024-01", "UTCID04", "B", Pre = "Document audiences are BUSINESS or ASSOCIATION", Input = "List with audience 'OTHER'",
        Return = "Nothing read", Exception = "BusinessException 400 INVALID_DOCUMENT_AUDIENCE")]
    public async Task FN024_01_UTCID04_UnknownAudienceIsRejected()
    {
        await Expect.Failure(() => Read(new(null, null, 1, 10, "OTHER")), "INVALID_DOCUMENT_AUDIENCE");
        Assert.Equal(0, _store.Reads);
    }
}

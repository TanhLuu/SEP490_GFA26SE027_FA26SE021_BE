using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.GetUploadBudget;

namespace BizConnect.CompanyMembership.UnitTests.Features.Knowledge.Queries;

// FN-031-02 View, download and check the document quota
public sealed class GetUploadBudgetTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private static readonly AssociationKnowledgeOptions Options=new(1024,3,[".txt"],256,TimeSpan.FromMinutes(3),10);

    private Task<KnowledgeUploadBudgetView> Read(GetKnowledgeUploadBudgetQuery request, CancellationToken ct = default) =>
        new GetKnowledgeUploadBudgetQueryHandler(Options, _actor).Handle(request, ct);

    [Fact, UnitCase("FN-031-02", "UTCID01", "N", Pre = "Max file 1,024 bytes; multipart overhead 256 bytes", Input = "Request budget with content length 1,280",
        Return = "Budget accepted: file 1,024, request 1,280 bytes", Exception = "None")]
    public async Task FN031_02_UTCID01_AllowsExactFilePlusMultipartBudget()
    {
        var result = await Read(new(TestData.TenantId, 1280));

        Assert.Equal((1024L, 1280L), (result.MaximumFileBytes, result.MaximumRequestBytes));
    }

}

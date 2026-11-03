using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
using BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.GetUploadBudget;

namespace BizConnect.CompanyMembership.UnitTests.Features.Knowledge.Queries;

// FN-031-02 View, download and check document limits
public sealed class GetUploadBudgetTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private static readonly AssociationKnowledgeOptions Options=new(1024,3,[".txt"],256,TimeSpan.FromMinutes(3),10);

    private Task<KnowledgeUploadBudgetView> Read(GetKnowledgeUploadBudgetQuery request, CancellationToken ct = default) =>
        new GetKnowledgeUploadBudgetQueryHandler(Options, _actor).Handle(request, ct);

    [Fact, UnitCase("FN-031-02", "UTCID01", "N", Pre = "Valid stored state", Input = "ContentLength equals max file plus overhead",
        Return = "Exact request budget accepted", Exception = "None")]
    public async Task FN031_02_UTCID01_AllowsExactFilePlusMultipartBudget()
    {
        var result = await Read(new(TestData.TenantId, 1280));

        Assert.Equal((1024L, 1280L), (result.MaximumFileBytes, result.MaximumRequestBytes));
    }

    [Fact, UnitCase("FN-031-02", "UTCID02", "B", Pre = "Valid stored state", Input = "1281 bytes; budget 1280",
        Return = "Request rejected", Exception = "BusinessException:413")]
    public async Task FN031_02_UTCID02_RejectsRequestOneByteOverBudget()
    {
        await Expect.Failure(() => Read(new(TestData.TenantId, 1281)), "KNOWLEDGE_DOCUMENT_FILE_TOO_LARGE", status: 413);
        Assert.Equal(0, _store.Saves);
    }
}

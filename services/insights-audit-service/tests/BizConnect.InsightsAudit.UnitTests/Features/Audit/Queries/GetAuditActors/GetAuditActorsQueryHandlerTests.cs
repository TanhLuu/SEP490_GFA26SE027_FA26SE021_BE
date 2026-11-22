using BizConnect.InsightsAudit.Application.Features.Audit.Queries.GetAuditActors;
using BizConnect.InsightsAudit.Application.Features.Audit;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.Audit.Queries.GetAuditActors;

public sealed class GetAuditActorsQueryHandlerTests
{
    private sealed class FakeNames : IAuditActorNames
    {
        public int Calls { get; private set; }
        public Task<IReadOnlyList<AuditActorLabel>> ReadAsync(Guid tenant, IReadOnlyCollection<Guid> accounts, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult<IReadOnlyList<AuditActorLabel>>(accounts.Select(id => new AuditActorLabel(id, "ACCOUNT", "Tên")).ToArray());
        }
    }

    private readonly FakeNames _names = new();

    private Task<IReadOnlyList<AuditActorLabel>> Read(TestActor actor, params Guid[] ids) =>
        new GetAuditActorsQueryHandler(actor, _names).Handle(new GetAuditActorsQuery(TestData.Tenant, ids), default);

    [Fact]
    public async Task ResolvesEachActorOnce()
    {
        var id = Guid.NewGuid();

        var labels = await Read(new TestActor(), id, id, Guid.NewGuid());

        Assert.Equal(2, labels.Count);
    }
}

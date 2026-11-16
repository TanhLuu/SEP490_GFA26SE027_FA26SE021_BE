using BizConnect.InsightsAudit.Application.Features.Audit;
using BizConnect.InsightsAudit.Application.Features.Audit.Queries.GetAuditActors;
using BizConnect.InsightsAudit.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.Audit.Queries;

// FN-060-01 Look up activity logs: who performed each action
public sealed class GetAuditActorsTests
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

    [Fact, UnitCase("FN-060-01", "UTCID09", "N", Pre = "Association admin with audit permission", Input = "Two actor ids, one repeated",
        Return = "One label per distinct account")]
    public async Task FN060_01_UTCID09_ResolvesEachActorOnce()
    {
        var id = Guid.NewGuid();

        var labels = await Read(new TestActor(), id, id, Guid.NewGuid());

        Assert.Equal(2, labels.Count);
    }

}

using BizConnect.IAM.Application.Features.Insights;
using BizConnect.IAM.Application.Features.Insights.Queries.GetAuditActorNames;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Insights.Queries.GetAuditActorNames;

public sealed class GetAuditActorNamesQueryHandlerTests
{
    private sealed class Names : IAuditActorNameReader
    {
        public IReadOnlyCollection<Guid> Asked { get; private set; } = [];
        public Task<IReadOnlyList<AuditActorName>> ReadAsync(IReadOnlyCollection<Guid> accounts, CancellationToken ct)
        {
            Asked = accounts;
            return Task.FromResult<IReadOnlyList<AuditActorName>>(accounts.Select(a => new AuditActorName(a, "ACCOUNT", "Nguyễn Văn A")).ToList());
        }
    }

    private readonly Names _names = new();

    private Task<IReadOnlyList<AuditActorName>> Read(params Guid[] accounts) =>
        new GetAuditActorNamesQueryHandler(_names).Handle(new(Guid.NewGuid(), accounts), default);

    [Fact]
    public async Task ReadsEachAccountOnce()
    {
        var actor = Guid.NewGuid();

        var names = await Read(actor, actor, Guid.Empty);

        Assert.Equal(actor, Assert.Single(names).AccountId);
    }

    [Fact]
    public async Task AsksForAtMostFiftyAccounts()
    {
        await Read(Enumerable.Range(0, 51).Select(_ => Guid.NewGuid()).ToArray());

        Assert.Equal(GetAuditActorNamesQueryHandler.MaximumAccounts, _names.Asked.Count);
    }
}

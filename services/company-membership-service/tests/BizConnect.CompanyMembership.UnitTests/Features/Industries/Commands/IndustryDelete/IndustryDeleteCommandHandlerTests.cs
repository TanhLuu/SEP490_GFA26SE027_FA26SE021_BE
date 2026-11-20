using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.Industries;
using BizConnect.CompanyMembership.Application.Features.Industries.Commands.IndustryDelete;

namespace BizConnect.CompanyMembership.UnitTests.Features.Industries.Commands.IndustryDelete;

public sealed class IndustryDeleteCommandHandlerTests
{
    private readonly FakeCompanyStore _store = new();
    private readonly TestActor _actor = new();
    private readonly TestClock _clock = new();
    private IndustryCatalogActions Actions() => new(_store,_actor,_clock,_store);

    private Task Delete(Guid id) => new IndustryDeleteCommandHandler(Actions(), _store, _actor, _store).Handle(new(id), default);

    [Fact]
    public async Task DeletesUnusedIndustry()
    {
        var row = _store.Seed(TestData.Industry());

        await Delete(row.IndustryId);

        Assert.Empty(_store.Rows<Industry>());
        Assert.Single(_store.Removed);
        Assert.Equal(1, _store.Saves);
    }

}

using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.CloseBusinessNeed;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.BusinessNeeds.Commands.CloseBusinessNeed;

public sealed class CloseBusinessNeedCommandHandlerTests
{
    private readonly NetworkWorld _w = new();

    private BusinessNeed Active()
    {
        var need = BusinessNeedRules.Create(_w.A, _w.Actor.AccountId!.Value,
            new("Bán 20 tấn cà phê", "Robusta loại 1", "SELL", ProductCategoryId: TestData.ProductCategoryId), [_w.Tenant], TestData.T0);
        need.Activate(0, TestData.T0);
        _w.Needs.Needs.Add(need);
        return need;
    }

    private Task<BusinessNeedView> Close(Guid id, long version) =>
        new CloseBusinessNeedCommandHandler(_w.NeedActions()).Handle(new(_w.A, id, version), default);

    [Fact]
    public async Task ActivePostIsClosed() => Assert.Equal("CLOSED", (await Close(Active().BusinessNeedId, 1)).Status);

    [Fact]
    public Task StaleVersionIsConflict() => Expect.Failure(() => Close(Active().BusinessNeedId, 0), "NEED_VERSION_CONFLICT");

    [Fact]
    public Task NegativeVersionIsRejected() => Expect.Failure(() => Close(Active().BusinessNeedId, -1), "INVALID_EXPECTED_VERSION");
}

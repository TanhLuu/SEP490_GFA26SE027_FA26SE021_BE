using BizConnect.BillingPayment.Application.Features.PayoutAccounts;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Queries.GetAvailability;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.PayoutAccounts.Queries.GetAvailability;

public sealed class GetAvailabilityQueryHandlerTests
{
    private readonly PayoutStore _store = new();

    private Task<PayoutAvailability> Read() => new GetAvailabilityQueryHandler(_store).Handle(new(), default);

    [Fact]
    public async Task ActivePlatformAccountMeansPaymentsAreAvailable()
    {
        _store.Add(Make.Account(null, "PLATFORM"));

        Assert.Equal(new PayoutAvailability(true, "PAYOS", "PayOS"), await Read());
    }

    [Fact]
    public async Task InactivePlatformAccountIsNotAvailable()
    {
        _store.Add(Make.Account(null, "PLATFORM", ActiveStatus.INACTIVE));
        _store.Add(Make.Account(Guid.NewGuid(), "ASSOCIATION"));

        Assert.Equal(new PayoutAvailability(false, null, null), await Read());
    }
}

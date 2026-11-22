using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Queries.GetPayoutReviews;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.PayoutAccounts.Queries.GetPayoutReviews;

public sealed class GetPayoutReviewsQueryHandlerTests
{
    private readonly PayoutStore _store = new();
    private readonly Guid _tenant = Guid.NewGuid();

    private PayoutAccount Request(Guid tenant, PayoutReviewStatus status)
    {
        var account = Make.Account(tenant, "MERCHANT-" + status, ActiveStatus.INACTIVE);
        (account.ReviewStatus, account.SubmittedAt) = (status, TestData.T0.AddHours(-1));
        _store.Add(account);
        return account;
    }

    private Task<IReadOnlyList<PayoutAccountView>> Read(Guid? tenant = null, PayoutReviewStatus? status = null, BillingIdentity? who = null) =>
        new GetPayoutReviewsQueryHandler(new(Who.Actor(who ?? Who.SuperAdmin())), _store).Handle(new(tenant, status), default);

    [Fact]
    public async Task SuperAdminSeesRequestsOfEveryAssociation()
    {
        Request(_tenant, PayoutReviewStatus.PENDING);
        Request(Guid.NewGuid(), PayoutReviewStatus.APPROVED);
        _store.Add(Make.Account(null, "PLATFORM"));

        Assert.Equal(2, (await Read()).Count);
    }

    [Fact]
    public async Task FiltersByAssociationAndStatus()
    {
        var pending = Request(_tenant, PayoutReviewStatus.PENDING);
        Request(_tenant, PayoutReviewStatus.REJECTED);
        Request(Guid.NewGuid(), PayoutReviewStatus.PENDING);

        var rows = await Read(_tenant, PayoutReviewStatus.PENDING);

        Assert.Equal(pending.PayoutAccountId, Assert.Single(rows).PayoutAccountId);
    }
}

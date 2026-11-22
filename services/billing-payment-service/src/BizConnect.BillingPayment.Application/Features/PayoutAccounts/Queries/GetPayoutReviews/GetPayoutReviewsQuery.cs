using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Domain.Enums;
namespace BizConnect.BillingPayment.Application.Features.PayoutAccounts.Queries.GetPayoutReviews;
/// <summary>Super Admin: association account requests, of every association or one, optionally by review status.</summary>
public sealed record GetPayoutReviewsQuery(Guid? TenantId, PayoutReviewStatus? Status) : IQuery<IReadOnlyList<PayoutAccountView>>;

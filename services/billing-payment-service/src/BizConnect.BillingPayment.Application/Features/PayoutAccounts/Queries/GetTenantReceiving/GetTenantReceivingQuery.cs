using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Domain.Enums;
namespace BizConnect.BillingPayment.Application.Features.PayoutAccounts.Queries.GetTenantReceiving;
public sealed record GetTenantReceivingQuery(InvoiceSourceType Source, Guid TenantId) : IQuery<TenantReceiving>;
/// <summary>Yes/no only: the asking service never sees the account.</summary>
public sealed record TenantReceiving(bool Available);

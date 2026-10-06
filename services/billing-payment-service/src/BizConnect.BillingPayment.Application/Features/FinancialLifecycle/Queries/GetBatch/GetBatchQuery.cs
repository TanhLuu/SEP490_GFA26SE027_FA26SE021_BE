using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Finance;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Queries.GetBatch;

public sealed record GetBatchQuery(
    Guid Id) : IQuery<ReconciliationView>;

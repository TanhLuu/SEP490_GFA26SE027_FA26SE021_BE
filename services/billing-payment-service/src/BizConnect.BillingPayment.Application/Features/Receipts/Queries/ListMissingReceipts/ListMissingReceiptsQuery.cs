using MediatR;

namespace BizConnect.BillingPayment.Application.Features.Receipts.Queries.ListMissingReceipts;
public sealed record ListMissingReceiptsQuery(Guid[] Skip) : IRequest<AutomaticReceiptCandidate[]>;

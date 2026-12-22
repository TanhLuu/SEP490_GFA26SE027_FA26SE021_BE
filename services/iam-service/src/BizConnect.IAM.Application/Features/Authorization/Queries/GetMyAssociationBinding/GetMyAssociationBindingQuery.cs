using BizConnect.IAM.Application.Abstractions;
using MediatR;

namespace BizConnect.IAM.Application.Features.Authorization.Queries.GetMyAssociationBinding;

/// <summary>Self-only: true when the caller's account administers an association, a closed one included, so it can never
/// become the owner of a company.</summary>
public sealed record GetMyAssociationBindingQuery : IRequest<bool>;

public sealed class GetMyAssociationBindingQueryHandler(IProvisioningLedger ledger, ICurrentAccount current)
    : IRequestHandler<GetMyAssociationBindingQuery, bool>
{
    public Task<bool> Handle(GetMyAssociationBindingQuery request, CancellationToken ct) =>
        AssociationAdminBinding.ExistsAsync(ledger, current.AccountId, null, ct);
}

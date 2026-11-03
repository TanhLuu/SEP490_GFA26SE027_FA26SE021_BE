using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageRenew;
public sealed class PackageRenewCommandHandler(MembershipPackageActions actions) : IRequestHandler<PackageRenewCommand, PackagePurchaseResult>
{
    public Task<PackagePurchaseResult> Handle(PackageRenewCommand request, CancellationToken ct)
    {
        var company = request.company;
        var memberId = request.memberId;
        var input = request.input;
        Rules.Require(input.ExpectedSubscriptionId != Guid.Empty, 400, "RENEWAL_PREVIEW_REQUIRED");
        return actions.PurchaseCoreAsync(company, memberId, new() { PackageVersionId = input.ExpectedPackageVersionId, ClientRequestId = input.ClientRequestId }, MembershipPackageOperation.RENEW, input.ExpectedSubscriptionId, ct);
    }
}

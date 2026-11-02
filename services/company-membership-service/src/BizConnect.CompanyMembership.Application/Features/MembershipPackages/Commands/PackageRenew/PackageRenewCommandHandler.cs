using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageRenew;
public sealed class PackageRenewCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IBillingMembershipFeeClient billing, MediatR.ISender quota, ITargetTenantValidation tenants, MediatR.ISender promotions, IMembershipStore memberships, MediatR.ISender mediator, MediatR.ISender? allowances = null) : MembershipPackageContext(store, actor, clock, billing, quota, tenants, promotions, memberships, mediator, allowances), IRequestHandler<PackageRenewCommand, PackagePurchaseResult>
{
    public Task<PackagePurchaseResult> Handle(PackageRenewCommand request, CancellationToken ct)
    {
        var company = request.company;
        var memberId = request.memberId;
        var input = request.input;
        Rules.Require(input.ExpectedSubscriptionId != Guid.Empty, 400, "RENEWAL_PREVIEW_REQUIRED");
        return PurchaseCoreAsync(company, memberId, new() { PackageVersionId = input.ExpectedPackageVersionId, ClientRequestId = input.ClientRequestId }, MembershipPackageOperation.RENEW, input.ExpectedSubscriptionId, ct);
    }
}

using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageChangePlan;
public sealed class PackageChangePlanCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IBillingMembershipFeeClient billing, MediatR.ISender quota, ITargetTenantValidation tenants, MediatR.ISender promotions, IMembershipStore memberships, MediatR.ISender mediator, MediatR.ISender? allowances = null) : MembershipPackageContext(store, actor, clock, billing, quota, tenants, promotions, memberships, mediator, allowances), IRequestHandler<PackageChangePlanCommand, PackagePurchaseResult>
{
    public Task<PackagePurchaseResult> Handle(PackageChangePlanCommand request, CancellationToken ct)
    {
        var company = request.company;
        var memberId = request.memberId;
        var input = request.input;
        Rules.Require(input.AcceptRemainingTimeLoss, 400, "REMAINING_TIME_LOSS_ACCEPTANCE_REQUIRED");
        return PurchaseCoreAsync(company, memberId, new() { PackageVersionId = input.PackageVersionId, ClientRequestId = input.ClientRequestId }, MembershipPackageOperation.CHANGE_PLAN, null, ct);
    }
}

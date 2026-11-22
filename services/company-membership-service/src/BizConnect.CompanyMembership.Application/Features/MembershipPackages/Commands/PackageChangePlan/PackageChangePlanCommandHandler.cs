using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageChangePlan;
public sealed class PackageChangePlanCommandHandler(MembershipPackageActions actions) : IRequestHandler<PackageChangePlanCommand, PackagePurchaseResult>
{
    public Task<PackagePurchaseResult> Handle(PackageChangePlanCommand request, CancellationToken ct)
    {
        var company = request.company;
        var memberId = request.memberId;
        var input = request.input;
        Rules.Require(input.AcceptRemainingTimeLoss, 400, "REMAINING_TIME_LOSS_ACCEPTANCE_REQUIRED");
        return actions.PurchaseCoreAsync(company, memberId, new() { PackageVersionId = input.PackageVersionId, ClientRequestId = input.ClientRequestId }, MembershipPackageOperation.CHANGE_PLAN, null, ct);
    }
}

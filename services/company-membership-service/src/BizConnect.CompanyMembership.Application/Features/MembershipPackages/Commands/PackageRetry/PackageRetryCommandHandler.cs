using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageRetry;
public sealed class PackageRetryCommandHandler(MembershipPackageActions actions, ICompanyDataStore store) : IRequestHandler<PackageRetryCommand, PackagePurchaseResult>
{
    public async Task<PackagePurchaseResult> Handle(PackageRetryCommand request, CancellationToken ct)
    {
        var company = request.company;
        var memberId = request.memberId;
        var subscriptionId = request.subscriptionId;
        var member = await actions.OwnerAsync(company, memberId, ct);
        var term = await store.FindAsync<MembershipPackageSubscription>(x => x.MembershipId == memberId && x.SubscriptionId == subscriptionId, ct) ?? throw new BusinessException(404, "PACKAGE_SUBSCRIPTION_NOT_FOUND");
        return await actions.ProvisionAsync(member, term, ct);
    }
}

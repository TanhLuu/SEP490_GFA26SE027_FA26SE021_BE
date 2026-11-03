using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageCancel;
public sealed class PackageCancelCommandHandler(MembershipPackageActions membershipPackageActions) : IRequestHandler<PackageCancelCommand, PackageSubscriptionView>
{
    public Task<PackageSubscriptionView> Handle(PackageCancelCommand request, CancellationToken ct) => membershipPackageActions.PackageCancelAsync(request.company, request.memberId, request.subscriptionId, ct);
}

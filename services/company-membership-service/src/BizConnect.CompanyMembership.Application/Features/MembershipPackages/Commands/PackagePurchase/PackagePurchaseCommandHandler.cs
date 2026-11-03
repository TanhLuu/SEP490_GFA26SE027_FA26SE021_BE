using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackagePurchase;
public sealed class PackagePurchaseCommandHandler(MembershipPackageActions actions) : IRequestHandler<PackagePurchaseCommand, PackagePurchaseResult>
{
    public async Task<PackagePurchaseResult> Handle(PackagePurchaseCommand request, CancellationToken ct)
    {
        var company = request.company;
        var memberId = request.memberId;
        var input = request.input;
        return await actions.PurchaseCoreAsync(company, memberId, input, MembershipPackageOperation.PURCHASE, null, ct);
    }
}

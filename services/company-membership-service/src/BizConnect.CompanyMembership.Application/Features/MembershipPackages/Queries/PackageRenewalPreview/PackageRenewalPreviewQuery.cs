using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Queries.PackageRenewalPreview;
public sealed record PackageRenewalPreviewQuery(Guid company, Guid memberId) : IRequest<MembershipRenewalPreview>;

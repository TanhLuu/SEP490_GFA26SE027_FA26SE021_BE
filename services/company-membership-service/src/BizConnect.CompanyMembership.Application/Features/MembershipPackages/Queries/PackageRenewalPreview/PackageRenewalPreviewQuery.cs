using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Queries.PackageRenewalPreview;
public sealed record PackageRenewalPreviewQuery(Guid company, Guid memberId) : IRequest<MembershipRenewalPreview>;

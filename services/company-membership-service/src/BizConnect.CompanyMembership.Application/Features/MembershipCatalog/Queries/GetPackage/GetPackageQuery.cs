using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetPackage;
public sealed record GetPackageQuery(Guid TenantId, Guid PackageId) : IQuery<MembershipPackageView>;

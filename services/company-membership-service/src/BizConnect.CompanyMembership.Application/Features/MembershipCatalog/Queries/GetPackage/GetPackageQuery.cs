using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetPackage;
public sealed record GetPackageQuery(Guid TenantId, Guid PackageId) : IQuery<MembershipPackage>;

using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.ListPackages;
public sealed record ListPackagesQuery(Guid TenantId, ActiveStatus? Status, int PageNumber, int PageSize, string? Search = null, string? BillingCycle = null) : IQuery<MembershipPage<MembershipPackageView>>;

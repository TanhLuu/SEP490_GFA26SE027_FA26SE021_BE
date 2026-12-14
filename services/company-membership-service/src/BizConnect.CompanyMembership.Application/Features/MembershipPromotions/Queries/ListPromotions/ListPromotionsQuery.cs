using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipPromotions;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Queries.ListPromotions;
/// <param name="Status">CURRENT (running, used up or scheduled), ENDED, or null for all.</param>
/// <param name="Search">Part of the promotion name.</param>
public sealed record ListPromotionsQuery(Guid TenantId, Guid? PackageId, string? Status = null, string? Search = null, int Page = 1, int PageSize = 20) : IQuery<MembershipPage<PromotionView>>;

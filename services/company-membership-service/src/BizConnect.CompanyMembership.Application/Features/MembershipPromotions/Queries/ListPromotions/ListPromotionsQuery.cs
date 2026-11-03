using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipPromotions;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Queries.ListPromotions;
public sealed record ListPromotionsQuery(Guid TenantId, Guid? PackageId) : IQuery<IReadOnlyList<PromotionView>>;

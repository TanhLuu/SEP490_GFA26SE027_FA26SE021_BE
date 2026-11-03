using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Queries.ListPromotions;
public sealed record ListPromotionsQuery(Guid TenantId, Guid? PackageId) : IQuery<IReadOnlyList<PromotionView>>;

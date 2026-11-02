using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Queries.PromotionApplicable;
public sealed record PromotionApplicableQuery(Guid tenantId, Guid packageId, PackagePurchaseKind kind, DateTimeOffset now) : IRequest<MembershipPackagePromotion?>;

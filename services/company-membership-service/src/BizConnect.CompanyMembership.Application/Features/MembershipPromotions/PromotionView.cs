using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPromotions;
/// <summary>State: SCHEDULED, RUNNING, FULL (limit reached), ENDED. Redemptions: purchases holding it (unpaid or paid).</summary>
public sealed record PromotionView(MembershipPackagePromotion Promotion, string State, int Redemptions);

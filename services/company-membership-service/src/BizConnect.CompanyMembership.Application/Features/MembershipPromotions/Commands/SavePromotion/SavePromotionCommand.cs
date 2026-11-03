using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipPromotions;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.SavePromotion;
/// <summary>Creates a promotion when PromotionId is null, otherwise updates it.</summary>
public sealed record SavePromotionCommand(Guid TenantId, Guid? PromotionId, PromotionInput Input) : ICommand<PromotionView>, ITenantMutation;

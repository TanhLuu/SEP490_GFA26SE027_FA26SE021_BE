using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipPromotions;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.EndPromotion;
public sealed record EndPromotionCommand(Guid TenantId, Guid PromotionId) : ICommand<PromotionView>, ITenantMutation;

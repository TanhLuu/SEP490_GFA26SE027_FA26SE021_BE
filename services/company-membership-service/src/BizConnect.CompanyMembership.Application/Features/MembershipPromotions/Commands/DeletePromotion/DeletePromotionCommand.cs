using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.DeletePromotion;
public sealed record DeletePromotionCommand(Guid TenantId, Guid PromotionId) : ICommand<bool>, ITenantMutation;

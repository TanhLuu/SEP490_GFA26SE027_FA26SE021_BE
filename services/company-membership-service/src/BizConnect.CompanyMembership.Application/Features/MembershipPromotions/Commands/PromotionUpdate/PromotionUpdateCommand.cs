using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.PromotionUpdate;
public sealed record PromotionUpdateCommand(Guid tenantId, Guid id, PromotionInput input) : IRequest<PromotionView>;

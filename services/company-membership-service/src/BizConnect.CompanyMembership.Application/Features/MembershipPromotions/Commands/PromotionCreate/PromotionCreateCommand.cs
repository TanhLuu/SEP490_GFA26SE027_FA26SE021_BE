using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.PromotionCreate;
public sealed record PromotionCreateCommand(Guid tenantId, PromotionInput input) : IRequest<PromotionView>;

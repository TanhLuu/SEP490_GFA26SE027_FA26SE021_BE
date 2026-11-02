using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.PromotionHydrate;
public sealed record PromotionHydrateCommand(IReadOnlyList<MembershipPackage> packages) : IRequest;

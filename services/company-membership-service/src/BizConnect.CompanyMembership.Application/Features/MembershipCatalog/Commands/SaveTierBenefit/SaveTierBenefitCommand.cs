using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SaveTierBenefit;

public sealed record SaveTierBenefitCommand(Guid TenantId, Guid TierId, Guid? BenefitId, BenefitInput Input) : ICommand<MembershipTierBenefit>;

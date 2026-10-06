using BizConnect.CompanyMembership.Application.Abstractions.Messaging;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.RemoveTierBenefit;

public sealed record RemoveTierBenefitCommand(Guid TenantId, Guid TierId, Guid BenefitId) : ICommand<bool>;

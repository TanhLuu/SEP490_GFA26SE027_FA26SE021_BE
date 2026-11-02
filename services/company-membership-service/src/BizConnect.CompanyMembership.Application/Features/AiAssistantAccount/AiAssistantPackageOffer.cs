using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Features.AiAssistantAccount;
public sealed record AiAssistantPackageOffer(string Name, decimal Price, string BillingCycle, IReadOnlyList<AiAssistantPackageBenefit> Benefits);

using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Features.AiAssistantAccount;
public sealed record AiAssistantPackageBenefit(string Code, string Name, string Unit, bool Included, long? Limit);

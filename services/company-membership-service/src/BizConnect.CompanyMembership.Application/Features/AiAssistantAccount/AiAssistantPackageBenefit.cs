
using MediatR;
namespace BizConnect.CompanyMembership.Application.Features.AiAssistantAccount;
public sealed record AiAssistantPackageBenefit(string Code, string Name, string Unit, bool Included, long? Limit);

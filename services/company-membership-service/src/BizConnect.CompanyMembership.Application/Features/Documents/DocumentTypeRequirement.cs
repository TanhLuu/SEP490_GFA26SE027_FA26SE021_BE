using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Documents;
public sealed record DocumentTypeRequirement(string Code, string Name, string? Description = null);

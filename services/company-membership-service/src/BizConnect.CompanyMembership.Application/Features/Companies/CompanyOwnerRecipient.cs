using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies;
public sealed record CompanyOwnerRecipient(Guid CompanyId, Guid AccountId, string Email, string DisplayName, string? Phone = null);

using MediatR;

namespace BizConnect.CompanyMembership.Application.IntegrationEvents;
public sealed record CompanyOwnerAccessResult(string State, bool AlreadyApplied, Guid? AssignmentId);

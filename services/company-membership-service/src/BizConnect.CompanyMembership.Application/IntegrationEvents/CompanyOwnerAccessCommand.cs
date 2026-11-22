using MediatR;

namespace BizConnect.CompanyMembership.Application.IntegrationEvents;
// Only a committed approval can produce this command. Role and scope are fixed by IAM, never supplied.
public sealed record CompanyOwnerAccessCommand(Guid CommandId, Guid AccountId, Guid CompanyId, long LifecycleVersion, string Action = "ACTIVATE");

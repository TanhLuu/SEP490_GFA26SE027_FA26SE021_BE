namespace BizConnect.CompanyMembership.Application.Business;

// Only a committed approval can produce this command. Role and scope are fixed by IAM, never supplied.
public sealed record CompanyOwnerAccessCommand(Guid CommandId, Guid AccountId, Guid CompanyId,
    long LifecycleVersion, string Action = "ACTIVATE");
public sealed record CompanyOwnerAccessResult(string State, bool AlreadyApplied, Guid? AssignmentId);
public interface IIamCompanyOwnerClient
{
    Task<CompanyOwnerAccessResult> ExecuteAsync(CompanyOwnerAccessCommand command, CancellationToken ct);
}

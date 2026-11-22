using MediatR;

namespace BizConnect.CompanyMembership.Application.IntegrationEvents;
public interface IIamCompanyOwnerClient
{
    Task<CompanyOwnerAccessResult> ExecuteAsync(CompanyOwnerAccessCommand command, CancellationToken ct);
}

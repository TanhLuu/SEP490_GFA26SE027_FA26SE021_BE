using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Meetings;

public sealed record CompanyRepresentative(Guid CompanyId, Guid AccountId, string DisplayName);

public interface ICompanyRepresentativeDirectory
{
    Task<IReadOnlyList<CompanyRepresentative>> GetAsync(Guid company, CancellationToken ct);
}

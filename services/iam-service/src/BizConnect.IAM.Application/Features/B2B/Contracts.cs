namespace BizConnect.IAM.Application.Features.B2B;

public sealed record CompanyRepresentation(Guid CompanyId, Guid AccountId, bool Represents);

public sealed record CompanyRepresentative(Guid CompanyId, Guid AccountId, string DisplayName);

public interface ICompanyRepresentationReader { Task<CompanyRepresentation> ReadAsync(Guid company, Guid account, CancellationToken ct); }

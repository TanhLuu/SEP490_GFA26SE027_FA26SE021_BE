using MediatR;
namespace BizConnect.IAM.Application.Features.B2B;
public sealed record CompanyRepresentation(Guid CompanyId, Guid AccountId, bool Represents);
public interface ICompanyRepresentationReader { Task<CompanyRepresentation> ReadAsync(Guid company, Guid account, CancellationToken ct); }
public sealed record GetCompanyRepresentationQuery(Guid CompanyId, Guid AccountId) : IRequest<CompanyRepresentation>;
public sealed class CompanyRepresentationHandler(ICompanyRepresentationReader reader) : IRequestHandler<GetCompanyRepresentationQuery, CompanyRepresentation>
{
    public Task<CompanyRepresentation> Handle(GetCompanyRepresentationQuery r, CancellationToken ct) => reader.ReadAsync(r.CompanyId, r.AccountId, ct);
}

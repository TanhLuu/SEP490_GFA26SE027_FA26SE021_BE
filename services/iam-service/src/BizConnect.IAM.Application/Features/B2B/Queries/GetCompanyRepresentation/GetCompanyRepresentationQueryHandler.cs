using MediatR;

namespace BizConnect.IAM.Application.Features.B2B.Queries.GetCompanyRepresentation;

public sealed class GetCompanyRepresentationQueryHandler(ICompanyRepresentationReader reader) : IRequestHandler<GetCompanyRepresentationQuery, CompanyRepresentation>
{
    public Task<CompanyRepresentation> Handle(GetCompanyRepresentationQuery r, CancellationToken ct) => reader.ReadAsync(r.CompanyId, r.AccountId, ct);
}

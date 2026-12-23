using BizConnect.IAM.Application.Common;
using MediatR;

namespace BizConnect.IAM.Application.Features.CompanyOwners.Queries.CompanyApplicant;

public sealed class CompanyApplicantQueryHandler(ICompanyApplicantLookup applicants) : IRequestHandler<CompanyApplicantQuery, CompanyApplicantContact>
{
    public async Task<CompanyApplicantContact> Handle(CompanyApplicantQuery request, CancellationToken ct)
    {
        if (request.AccountId == Guid.Empty) throw new IamException("INVALID_ACCOUNT_ID");
        return await applicants.FindAsync(request.AccountId, ct) ?? new(null, null);
    }
}

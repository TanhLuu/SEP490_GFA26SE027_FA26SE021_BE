using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Queries.ListVerificationCases;
public sealed class ListVerificationCasesQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage, MediatR.ISender suspensions, ICompanyQueryStore queries, IRegistrationStore registrationStore, IVerificationStore verificationStore, MediatR.ISender mediator) : CompanyVerificationContext(store, actor, clock, storage, suspensions, queries, registrationStore, verificationStore, mediator), IRequestHandler<ListVerificationCasesQuery, VerificationCasePage>
{
    public async Task<VerificationCasePage> Handle(ListVerificationCasesQuery request, CancellationToken ct)
    {
        var kind = request.Kind;
        var status = request.Status;
        var overdue = request.Overdue;
        var search = request.Search;
        var page = request.Page;
        var pageSize = request.PageSize;
        var companyId = request.CompanyId;
        var review = request.Review;
        await actor.SuperAdminAsync(ct);
        Rules.Page(page, pageSize);
        Rules.Require(search is null || search.Length <= 255, 400, "INVALID_SEARCH");
        Rules.Require(companyId != Guid.Empty, 400, "INVALID_COMPANY_ID");
        Rules.Require(kind is null || Enum.IsDefined(kind.Value), 400, "INVALID_KIND");
        Rules.Require(status is null || Enum.IsDefined(status.Value), 400, "INVALID_STATUS");
        return await verificationStore.VerificationCasesAsync(kind, status, overdue, search?.Trim(), clock.GetUtcNow(), page, pageSize, ct, companyId, review);
    }
}

using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.CreateChangeRequest;
public sealed class CreateChangeRequestCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage, MediatR.ISender suspensions, ICompanyQueryStore queries, IRegistrationStore registrationStore, IVerificationStore verificationStore, MediatR.ISender mediator) : CompanyVerificationContext(store, actor, clock, storage, suspensions, queries, registrationStore, verificationStore, mediator), IRequestHandler<CreateChangeRequestCommand, VerificationCaseView>
{
    public async Task<VerificationCaseView> Handle(CreateChangeRequestCommand request, CancellationToken ct)
    {
        var companyId = request.CompanyId;
        var input = request.Input;
        await actor.OwnerAsync(companyId, ct);
        return await store.SerializedAsync(companyId, async () =>
        {
            var company = await CompanyAsync(companyId, ct);
            Rules.Require(company.Status == CompanyStatus.ACTIVE, 409, "COMPANY_NOT_ACTIVE");
            Rules.Require(await OpenCaseAsync(companyId, VerificationCaseKind.CHANGE_REQUEST, ct)is null, 409, "VERIFICATION_CASE_ALREADY_OPEN");
            var now = clock.GetUtcNow();
            var item = new CompanyVerificationCase
            {
                CaseId = Guid.NewGuid(),
                CompanyId = companyId,
                Kind = VerificationCaseKind.CHANGE_REQUEST,
                Status = VerificationCaseStatus.AWAITING_OWNER,
                OpenedByAccountId = actor.AccountId,
                CreatedAt = now,
                UpdatedAt = now
            };
            await ProposeAsync(item, company, input, ct);
            store.Add(item);
            AddHistory(item, null, VerificationCaseStatus.AWAITING_OWNER, null, now);
            await store.SaveAsync(ct);
            return await ViewAsync(item, company, ct);
        }, ct);
    }
}

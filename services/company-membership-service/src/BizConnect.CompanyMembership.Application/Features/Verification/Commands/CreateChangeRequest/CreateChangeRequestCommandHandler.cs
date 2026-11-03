using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Verification;
namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.CreateChangeRequest;
public sealed class CreateChangeRequestCommandHandler(CompanyVerificationActions actions, ICompanyDataStore store, IBusinessActor actor, TimeProvider clock) : IRequestHandler<CreateChangeRequestCommand, VerificationCaseView>
{
    public async Task<VerificationCaseView> Handle(CreateChangeRequestCommand request, CancellationToken ct)
    {
        var companyId = request.CompanyId;
        var input = request.Input;
        await actor.OwnerAsync(companyId, ct);
        return await store.SerializedAsync(companyId, async () =>
        {
            var company = await actions.CompanyAsync(companyId, ct);
            Rules.Require(company.Status == CompanyStatus.ACTIVE, 409, "COMPANY_NOT_ACTIVE");
            Rules.Require(await actions.OpenCaseAsync(companyId, VerificationCaseKind.CHANGE_REQUEST, ct)is null, 409, "VERIFICATION_CASE_ALREADY_OPEN");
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
            await actions.ProposeAsync(item, company, input, ct);
            store.Add(item);
            actions.AddHistory(item, null, VerificationCaseStatus.AWAITING_OWNER, null, now);
            await store.SaveAsync(ct);
            return await actions.ViewAsync(item, company, ct);
        }, ct);
    }
}

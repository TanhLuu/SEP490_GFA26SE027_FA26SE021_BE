using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.VerificationStartReview;
public sealed class VerificationStartReviewCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage, MediatR.ISender suspensions, ICompanyQueryStore queries, IRegistrationStore registrationStore, IVerificationStore verificationStore, MediatR.ISender mediator) : CompanyVerificationContext(store, actor, clock, storage, suspensions, queries, registrationStore, verificationStore, mediator), IRequestHandler<VerificationStartReviewCommand, VerificationCaseView>
{
    public Task<VerificationCaseView> Handle(VerificationStartReviewCommand request, CancellationToken ct)
    {
        var caseId = request.caseId;
        var input = request.input;
        return DecideAsync(caseId, input.Version, (item, _, now) =>
        {
            Rules.Require(item.Status == VerificationCaseStatus.SUBMITTED, 409, "INVALID_VERIFICATION_TRANSITION");
            Move(item, VerificationCaseStatus.UNDER_REVIEW, null, now);
            return Task.CompletedTask;
        }, ct);
    }
}

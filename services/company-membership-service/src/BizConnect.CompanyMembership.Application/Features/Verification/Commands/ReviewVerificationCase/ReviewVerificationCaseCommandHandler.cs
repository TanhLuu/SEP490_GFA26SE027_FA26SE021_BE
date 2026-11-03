using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Verification;
namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.ReviewVerificationCase;
public sealed class ReviewVerificationCaseCommandHandler(CompanyVerificationActions companyVerificationActions) : IRequestHandler<ReviewVerificationCaseCommand, VerificationCaseView>
{
    public Task<VerificationCaseView> Handle(ReviewVerificationCaseCommand r, CancellationToken ct) => r.Action switch
    {
        "start-review" => companyVerificationActions.VerificationStartReviewAsync(r.CaseId, r.Input, ct),
        "approve" => companyVerificationActions.VerificationApproveAsync(r.CaseId, r.Input, ct),
        "reject" => companyVerificationActions.VerificationRejectAsync(r.CaseId, r.Input, ct),
        "withdraw" => companyVerificationActions.VerificationWithdrawAsync(r.CaseId, r.Input, ct),
        _ => throw new BusinessException(404, "NOT_FOUND")};
}

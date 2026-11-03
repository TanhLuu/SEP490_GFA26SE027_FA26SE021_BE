using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.ReviewVerificationCase;
public sealed class ReviewVerificationCaseCommandHandler(ISender service) : IRequestHandler<ReviewVerificationCaseCommand, VerificationCaseView>
{
    public Task<VerificationCaseView> Handle(ReviewVerificationCaseCommand r, CancellationToken ct) => r.Action switch
    {
        "start-review" => service.Send(new BizConnect.CompanyMembership.Application.Features.Verification.Commands.VerificationStartReview.VerificationStartReviewCommand(r.CaseId, r.Input), ct),
        "approve" => service.Send(new BizConnect.CompanyMembership.Application.Features.Verification.Commands.VerificationApprove.VerificationApproveCommand(r.CaseId, r.Input), ct),
        "reject" => service.Send(new BizConnect.CompanyMembership.Application.Features.Verification.Commands.VerificationReject.VerificationRejectCommand(r.CaseId, r.Input), ct),
        "withdraw" => service.Send(new BizConnect.CompanyMembership.Application.Features.Verification.Commands.VerificationWithdraw.VerificationWithdrawCommand(r.CaseId, r.Input), ct),
        _ => throw new BusinessException(404, "NOT_FOUND")};
}

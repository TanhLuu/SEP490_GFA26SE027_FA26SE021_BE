using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;
namespace BizConnect.CompanyMembership.Application.Features.Verification;

// Owner
public sealed record CreateChangeRequest(Guid CompanyId, ChangeRequestInput Input) : IRequest<VerificationCaseView>;
public sealed record UpdateChangeRequest(Guid CompanyId, Guid CaseId, ChangeRequestUpdateInput Input) : IRequest<VerificationCaseView>;
public sealed record UploadVerificationDocument(Guid CompanyId, Guid CaseId, long? Version, string Type, string Name, string ContentType, Stream Content)
    : IRequest<CompanyVerificationDocument>;
public sealed record DeleteVerificationDocument(Guid CompanyId, Guid CaseId, Guid DocumentId, VersionCommand Input) : IRequest;
public sealed record SubmitVerificationCase(Guid CompanyId, Guid CaseId, VersionCommand Input) : IRequest<VerificationCaseView>;
public sealed record CancelChangeRequest(Guid CompanyId, Guid CaseId, VersionCommand Input) : IRequest<VerificationCaseView>;
public sealed record RecallChangeRequest(Guid CompanyId, Guid CaseId, VersionCommand Input) : IRequest<VerificationCaseView>;
public sealed record ListMyVerificationCases(Guid CompanyId) : IRequest<IReadOnlyList<VerificationCaseView>>;
public sealed record GetMyVerificationCase(Guid CompanyId, Guid CaseId) : IRequest<VerificationCaseView>;
public sealed record DownloadVerificationDocument(Guid CaseId, Guid DocumentId, Guid? OwnerCompanyId) : IRequest<DocumentDownload>;
public sealed record ListProfileChanges(Guid CompanyId, bool Admin) : IRequest<IReadOnlyList<ProfileChangeView>>;
public sealed record ListChangeDocumentTypes(Guid CompanyId) : IRequest<IReadOnlyList<DocumentTypeRequirement>>;
// Platform
public sealed record OpenReverification(Guid CompanyId, ReverificationInput Input) : IRequest<VerificationCaseView>;
public sealed record ListVerificationCases(VerificationCaseKind? Kind, VerificationCaseStatus? Status, bool Overdue, string? Search, int Page, int PageSize,
    Guid? CompanyId = null, bool Review = false) : IRequest<VerificationCasePage>;
public sealed record CountVerificationCases : IRequest<VerificationQueueCounts>;
public sealed record GetVerificationCase(Guid CaseId) : IRequest<VerificationCaseView>;
public sealed record ReviewVerificationCase(Guid CaseId, string Action, VerificationDecisionInput Input) : IRequest<VerificationCaseView>;
public sealed record RequestVerificationInfo(Guid CaseId, VerificationMoreInfoInput Input) : IRequest<VerificationCaseView>;

public sealed class VerificationHandlers(CompanyVerificationService service) :
    IRequestHandler<CreateChangeRequest, VerificationCaseView>, IRequestHandler<UpdateChangeRequest, VerificationCaseView>,
    IRequestHandler<UploadVerificationDocument, CompanyVerificationDocument>, IRequestHandler<DeleteVerificationDocument>,
    IRequestHandler<SubmitVerificationCase, VerificationCaseView>, IRequestHandler<CancelChangeRequest, VerificationCaseView>,
    IRequestHandler<RecallChangeRequest, VerificationCaseView>,
    IRequestHandler<ListMyVerificationCases, IReadOnlyList<VerificationCaseView>>, IRequestHandler<GetMyVerificationCase, VerificationCaseView>,
    IRequestHandler<DownloadVerificationDocument, DocumentDownload>, IRequestHandler<ListProfileChanges, IReadOnlyList<ProfileChangeView>>,
    IRequestHandler<ListChangeDocumentTypes, IReadOnlyList<DocumentTypeRequirement>>,
    IRequestHandler<OpenReverification, VerificationCaseView>, IRequestHandler<ListVerificationCases, VerificationCasePage>,
    IRequestHandler<CountVerificationCases, VerificationQueueCounts>, IRequestHandler<GetVerificationCase, VerificationCaseView>,
    IRequestHandler<ReviewVerificationCase, VerificationCaseView>, IRequestHandler<RequestVerificationInfo, VerificationCaseView>
{
    public Task<VerificationCaseView> Handle(CreateChangeRequest r, CancellationToken ct) => service.CreateChangeRequestAsync(r.CompanyId, r.Input, ct);
    public Task<VerificationCaseView> Handle(UpdateChangeRequest r, CancellationToken ct) => service.UpdateChangeRequestAsync(r.CompanyId, r.CaseId, r.Input, ct);
    public Task<CompanyVerificationDocument> Handle(UploadVerificationDocument r, CancellationToken ct) =>
        service.UploadAsync(r.CompanyId, r.CaseId, r.Version, r.Type, r.Name, r.ContentType, r.Content, ct);
    public Task Handle(DeleteVerificationDocument r, CancellationToken ct) => service.DeleteDocumentAsync(r.CompanyId, r.CaseId, r.DocumentId, r.Input, ct);
    public Task<VerificationCaseView> Handle(SubmitVerificationCase r, CancellationToken ct) => service.SubmitAsync(r.CompanyId, r.CaseId, r.Input, ct);
    public Task<VerificationCaseView> Handle(CancelChangeRequest r, CancellationToken ct) => service.CancelAsync(r.CompanyId, r.CaseId, r.Input, ct);
    public Task<VerificationCaseView> Handle(RecallChangeRequest r, CancellationToken ct) => service.RecallAsync(r.CompanyId, r.CaseId, r.Input, ct);
    public Task<IReadOnlyList<VerificationCaseView>> Handle(ListMyVerificationCases r, CancellationToken ct) => service.MineAsync(r.CompanyId, ct);
    public Task<VerificationCaseView> Handle(GetMyVerificationCase r, CancellationToken ct) => service.GetMineAsync(r.CompanyId, r.CaseId, ct);
    public Task<DocumentDownload> Handle(DownloadVerificationDocument r, CancellationToken ct) => service.DownloadAsync(r.CaseId, r.DocumentId, r.OwnerCompanyId, ct);
    public Task<IReadOnlyList<ProfileChangeView>> Handle(ListProfileChanges r, CancellationToken ct) => service.ProfileChangesAsync(r.CompanyId, r.Admin, ct);
    public Task<IReadOnlyList<DocumentTypeRequirement>> Handle(ListChangeDocumentTypes r, CancellationToken ct) =>
        service.ChangeDocumentTypesAsync(r.CompanyId, ct);
    public Task<VerificationCaseView> Handle(OpenReverification r, CancellationToken ct) => service.OpenReverificationAsync(r.CompanyId, r.Input, ct);
    public Task<VerificationCasePage> Handle(ListVerificationCases r, CancellationToken ct) =>
        service.ListAsync(r.Kind, r.Status, r.Overdue, r.Search, r.Page, r.PageSize, ct, r.CompanyId, r.Review);
    public Task<VerificationQueueCounts> Handle(CountVerificationCases r, CancellationToken ct) => service.CountsAsync(ct);
    public Task<VerificationCaseView> Handle(GetVerificationCase r, CancellationToken ct) => service.GetAsync(r.CaseId, ct);
    public Task<VerificationCaseView> Handle(ReviewVerificationCase r, CancellationToken ct) => r.Action switch
    {
        "start-review" => service.StartReviewAsync(r.CaseId, r.Input, ct),
        "approve" => service.ApproveAsync(r.CaseId, r.Input, ct),
        "reject" => service.RejectAsync(r.CaseId, r.Input, ct),
        "withdraw" => service.WithdrawAsync(r.CaseId, r.Input, ct),
        _ => throw new BusinessException(404, "NOT_FOUND")
    };
    public Task<VerificationCaseView> Handle(RequestVerificationInfo r, CancellationToken ct) => service.RequestMoreInfoAsync(r.CaseId, r.Input, ct);
}

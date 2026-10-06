using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.AiContext.Commands.SyncAiContext;

public sealed class SyncAiContextCommandHandler(AiContextSync sync) : IRequestHandler<SyncAiContextCommand, AiContextSyncResult>
{
    public Task<AiContextSyncResult> Handle(SyncAiContextCommand request, CancellationToken cancellationToken)
        => sync.RunAsync(request.TenantId, request.PageNumber, request.PageSize, request.MaxPages, cancellationToken);
}

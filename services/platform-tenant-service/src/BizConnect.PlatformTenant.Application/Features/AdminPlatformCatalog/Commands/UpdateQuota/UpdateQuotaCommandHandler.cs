using BizConnect.PlatformTenant.Application.PlatformCatalog;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminPlatformCatalog.Commands.UpdateQuota;

public sealed class UpdateQuotaCommandHandler(IPlatformCatalogService service)
    : IRequestHandler<UpdateQuotaCommand, QuotaDefinitionResponse>
{
    public Task<QuotaDefinitionResponse> Handle(UpdateQuotaCommand request, CancellationToken cancellationToken) =>
        service.UpdateQuotaAsync(request.QuotaId, request.Request, cancellationToken);
}

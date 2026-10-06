using BizConnect.PlatformTenant.Application.PlatformCatalog;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminPlatformCatalog.Commands.CreateQuota;

public sealed class CreateQuotaCommandHandler(IPlatformCatalogService service)
    : IRequestHandler<CreateQuotaCommand, QuotaDefinitionResponse>
{
    public Task<QuotaDefinitionResponse> Handle(CreateQuotaCommand request, CancellationToken cancellationToken) =>
        service.CreateQuotaAsync(request.Request, cancellationToken);
}

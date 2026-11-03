using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.PlatformCatalog.PlatformCatalogRules;

namespace BizConnect.PlatformTenant.Application.Features.AdminPlatformCatalog.Commands.UpdateQuota;
public sealed class UpdateQuotaCommandHandler(ICatalogWriteStore writer, IQuotaCatalogStore quotaStore) : IRequestHandler<UpdateQuotaCommand, QuotaDefinitionResponse>
{
    public async Task<QuotaDefinitionResponse> Handle(UpdateQuotaCommand message, CancellationToken token)
    {
        Guid quotaId = message.QuotaId;
        UpdateQuotaDefinitionRequest request = message.Request;
        CancellationToken cancellationToken = token;
        var quota = await quotaStore.GetQuotaForUpdateAsync(quotaId, cancellationToken) ?? throw new NotFoundException($"QuotaDefinition '{quotaId}' was not found.");
        var unit = ImplementedCatalog.Definition.Quotas.SingleOrDefault(c => c.Code == quota.Code)?.Unit ?? request.Unit;
        quota.UpdateMetadata(request.Name, unit, request.Description);
        await writer.SaveChangesAsync(cancellationToken);
        return MapQuota(quota);
    }
}

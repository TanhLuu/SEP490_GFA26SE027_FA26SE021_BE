using MediatR;
using BizConnect.PlatformTenant.Domain.Rules;

using static BizConnect.PlatformTenant.Application.Features.PlatformCatalog.PlatformCatalogRules;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.UpdateQuota;
public sealed class UpdateQuotaCommandHandler(ICatalogWriteStore writer, IQuotaCatalogStore quotaStore) : IRequestHandler<UpdateQuotaCommand, QuotaDefinitionResponse>
{
    public async Task<QuotaDefinitionResponse> Handle(UpdateQuotaCommand message, CancellationToken cancellationToken)
    {
        Guid quotaId = message.QuotaId;
        UpdateQuotaDefinitionRequest request = message.Request;
        var quota = await quotaStore.GetQuotaForUpdateAsync(quotaId, cancellationToken) ?? throw new NotFoundException($"QuotaDefinition '{quotaId}' was not found.");
        var unit = ImplementedCatalog.Definition.Quotas.SingleOrDefault(c => c.Code == quota.Code)?.Unit ?? request.Unit;
        quota.UpdateMetadata(request.Name, unit, request.Description);
        await writer.SaveChangesAsync(cancellationToken);
        return MapQuota(quota);
    }
}

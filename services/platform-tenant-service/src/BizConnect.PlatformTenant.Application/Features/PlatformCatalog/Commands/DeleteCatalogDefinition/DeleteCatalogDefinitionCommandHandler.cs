using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.PlatformCatalog.PlatformCatalogRules;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.DeleteCatalogDefinition;
public sealed class DeleteCatalogDefinitionCommandHandler(ICatalogWriteStore writer, IFeatureCatalogStore featureStore, IQuotaCatalogStore quotaStore) : IRequestHandler<DeleteCatalogDefinitionCommand>
{
    public async Task Handle(DeleteCatalogDefinitionCommand message, CancellationToken ct)
    {
        var id = message.Id;
        var feature = message.Feature;
        {
            if (feature)
            {
                var entity = await featureStore.GetFeatureForUpdateAsync(id, ct) ?? throw new NotFoundException("Feature definition was not found.");
                if (ImplementedCatalog.Definition.Features.Any(f => f.Code == entity.Code && f.IsCore))
                    throw new ApplicationValidationException("Basic membership access cannot be deleted. Configure its quota instead.");
                if (await featureStore.ReferencedAsync(id, ct))
                    throw new ConflictException("A referenced feature must be retained for subscription history; mark it INACTIVE instead.");
                writer.Remove(entity);
            }
            else
            {
                var entity = await quotaStore.GetQuotaForUpdateAsync(id, ct) ?? throw new NotFoundException("Quota definition was not found.");
                if (await quotaStore.ReferencedAsync(id, ct))
                    throw new ConflictException("A referenced quota must be retained for subscription and usage history.");
                writer.Remove(entity);
            }

            await writer.SaveDeletionAsync(ct);
        }
    }
}

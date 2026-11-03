using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.PlatformCatalog.PlatformCatalogRules;

namespace BizConnect.PlatformTenant.Application.Features.AdminPlatformCatalog.Commands.CreateQuota;
public sealed class CreateQuotaCommandHandler(ICatalogWriteStore writer, IQuotaCatalogStore quotaStore) : IRequestHandler<CreateQuotaCommand, QuotaDefinitionResponse>
{
    public async Task<QuotaDefinitionResponse> Handle(CreateQuotaCommand message, CancellationToken token)
    {
        CreateQuotaDefinitionRequest request = message.Request;
        CancellationToken cancellationToken = token;
        var supported = ImplementedCatalog.Definition.Quotas.SingleOrDefault(c => c.Code == request.Code) ?? throw new ApplicationValidationException("Choose an implemented system quota.");
        var quota = QuotaDefinition.Create(request.Code, request.Name, supported.Unit, request.Description);
        if (await quotaStore.QuotaCodeExistsAsync(quota.Code, cancellationToken))
        {
            throw new ConflictException($"Quota code '{quota.Code}' already exists.");
        }

        await writer.AddQuotaAsync(quota, cancellationToken);
        return MapQuota(quota);
    }
}

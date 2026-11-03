using MediatR;
using BizConnect.PlatformTenant.Domain.Rules;

using static BizConnect.PlatformTenant.Application.Features.PlatformCatalog.PlatformCatalogRules;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.CreateQuota;
public sealed class CreateQuotaCommandHandler(ICatalogWriteStore writer, IQuotaCatalogStore quotaStore) : IRequestHandler<CreateQuotaCommand, QuotaDefinitionResponse>
{
    public async Task<QuotaDefinitionResponse> Handle(CreateQuotaCommand message, CancellationToken cancellationToken)
    {
        CreateQuotaDefinitionRequest request = message.Request;
        var supported = ImplementedCatalog.Definition.Quotas.SingleOrDefault(c => c.Code == request.Code) ?? throw new ApplicationValidationException("Choose an implemented system quota.");
        var quota = QuotaDefinitionRules.Create(request.Code, request.Name, supported.Unit, request.Description);
        if (await quotaStore.QuotaCodeExistsAsync(quota.Code, cancellationToken))
        {
            throw new ConflictException($"Quota code '{quota.Code}' already exists.");
        }

        await writer.AddQuotaAsync(quota, cancellationToken);
        return MapQuota(quota);
    }
}

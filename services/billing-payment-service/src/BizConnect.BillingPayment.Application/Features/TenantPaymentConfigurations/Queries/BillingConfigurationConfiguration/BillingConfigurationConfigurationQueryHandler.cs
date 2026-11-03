using BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;
using MediatR;
using static BizConnect.BillingPayment.Application.Common.BillingConfigurationRules;

namespace BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Queries.BillingConfigurationConfiguration;
public sealed class BillingConfigurationConfigurationQueryHandler(ITenantPaymentConfigurationStore storeTenantPaymentConfigurationStore) : IRequestHandler<BillingConfigurationConfigurationQuery, TenantPaymentConfiguration>
{
    public async Task<TenantPaymentConfiguration> Handle(BillingConfigurationConfigurationQuery command, CancellationToken ct)
    {
        var tenant = command.tenant;
        var id = command.id;
        return await storeTenantPaymentConfigurationStore.ConfigurationAsync(id, tenant, ct) ?? throw new BillingException(404, "TENANT_CONFIGURATION_NOT_FOUND");
    }
}

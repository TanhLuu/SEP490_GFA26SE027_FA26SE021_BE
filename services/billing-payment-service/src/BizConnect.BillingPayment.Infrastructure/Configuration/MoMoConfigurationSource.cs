using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Domain.Policies;
using Microsoft.Extensions.Configuration;

namespace BizConnect.BillingPayment.Infrastructure.Configuration;

// References are configured externally. This descriptor never resolves credentials or contacts MoMo.
public sealed class MoMoConfigurationSource(IConfiguration configuration) : IMoMoConfigurationSource
{
    public Task<MoMoEndpointConfiguration> PlatformAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var environmentText=configuration["MoMo:Environment"] ?? "Sandbox";
        if(!Enum.TryParse<MoMoEnvironment>(environmentText,false,out var environment) || !Enum.IsDefined(environment))
            throw new BillingException(503,"MOMO_ENVIRONMENT_INVALID");
        var merchant=configuration["MoMo:PlatformMerchantReference"];
        var reference=configuration["MoMo:PlatformSecretReference"];
        if(merchant is not null && !ConfigurationRules.Destination(merchant) || reference is not null && !ConfigurationRules.SecretReference(reference))
            throw new BillingException(503,"MOMO_CONFIGURATION_REFERENCE_INVALID");
        return Task.FromResult(new MoMoEndpointConfiguration(environment,
            new Uri(environment==MoMoEnvironment.Sandbox ? "https://test-payment.momo.vn" : "https://payment.momo.vn"),merchant,reference));
    }
}
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Common;
using System.Text.RegularExpressions;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using MediatR;
using BizConnect.BillingPayment.Application.Features.MerchantConfiguration;

namespace BizConnect.BillingPayment.Application.Features.MerchantConfiguration.Queries.GetConfiguration;
public sealed class GetMerchantConfigurationQueryHandler(IBillingActor actor, IMerchantStore storeMerchantStore, IMerchantReceivingStore storeMerchantReceivingStore) : MediatR.IRequestHandler<GetMerchantConfigurationQuery, MerchantConfigurationView>
{
    public async Task<MerchantConfigurationView> Handle(GetMerchantConfigurationQuery request, CancellationToken ct)
    {
        var scope = Authorize(request.TenantId);
        await Channel(request.ChannelId, ct);
        return await ViewAsync(request.ChannelId, await storeMerchantStore.CurrentAsync(scope.Type, scope.Id, request.ChannelId, ct), request.TenantId, ct);
    }

    private (string Type, Guid Id) Authorize(Guid? tenant)
    {
        if (tenant is not null)
        {
            actor.Association(tenant.Value);
            return ("TENANT", tenant.Value);
        }

        var user = actor.Identity;
        BillingActor.Require(user is not null, 401, "UNAUTHENTICATED");
        BillingActor.Require(user!.RoleKind == "SYSTEM" && user.RoleCode == "SUPER_ADMIN" && user.ScopeType == "PLATFORM" && user.ScopeId is null, 403, "MERCHANT_ADMINISTRATION_FORBIDDEN");
        return ("PLATFORM", Guid.Empty);
    }

    private async Task<PaymentChannel> Channel(Guid id, CancellationToken ct)
    {
        BillingActor.Require(id != Guid.Empty, 400, "INVALID_PAYMENT_CHANNEL_ID");
        var c = await storeMerchantStore.ChannelAsync(id, ct) ?? throw new BillingException(404, "PAYMENT_CHANNEL_NOT_FOUND");
        BillingActor.Require(ConfigurationRules.SupportedChannel(c), 409, "PAYMENT_CHANNEL_UNSUPPORTED");
        return c;
    }

    private static MerchantReceivingConfiguration? ReceivingView(TenantPaymentConfiguration? configuration) => configuration is null ? null : new(configuration.TenantPaymentConfigurationId, configuration.DestinationReference, configuration.Status, configuration.IsDefault);
    private async Task<MerchantConfigurationView> ViewAsync(Guid channel, MerchantCredential? credential, Guid? tenant, CancellationToken ct)
    {
        var current = tenant is { } owner && credential?.TenantPaymentConfigurationId is { } id ? await storeMerchantReceivingStore.ConfigurationAsync(id, owner, ct) : null;
        var receiving = tenant is { } scope ? await storeMerchantReceivingStore.DefaultForTenantAsync(scope, ct) : null;
        return new(channel, credential?.MerchantId, credential is not null, credential?.MerchantCredentialId, credential?.TenantPaymentConfigurationId, credential?.CreatedAt, TenantConfiguration: ReceivingView(current), ReceivingConfiguration: ReceivingView(receiving), SharedWithOtherUnits: credential is not null && await storeMerchantStore.SharedAsync(credential.ProviderCode, credential.MerchantId, credential.ScopeType, credential.ScopeId, ct));
    }
}

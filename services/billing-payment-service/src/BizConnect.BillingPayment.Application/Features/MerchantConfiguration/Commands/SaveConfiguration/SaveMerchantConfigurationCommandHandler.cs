using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Common;
using System.Text.RegularExpressions;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using MediatR;
using BizConnect.BillingPayment.Application.Features.MerchantConfiguration;

namespace BizConnect.BillingPayment.Application.Features.MerchantConfiguration.Commands.SaveConfiguration;
public sealed class SaveMerchantConfigurationCommandHandler(IBillingActor actor, IMerchantStore storeMerchantStore, IMerchantReceivingStore storeMerchantReceivingStore, IMerchantCipher cipher, TimeProvider clock, IWebhookRegistrar? webhooks = null) : MediatR.IRequestHandler<SaveMerchantConfigurationCommand, MerchantConfigurationView>
{
    public async Task<MerchantConfigurationView> Handle(SaveMerchantConfigurationCommand request, CancellationToken ct)
    {
        var scope = Authorize(request.TenantId);
        MerchantSecrets? saved = null;
        var provider = PaymentProvider.PAYOS;
        var view = await storeMerchantStore.InScopeTransactionAsync(scope.Id, async () =>
        {
            var channel = await Channel(request.ChannelId, ct);
            var input = request.Input;
            BillingActor.Require(!string.IsNullOrWhiteSpace(input.MerchantId), 400, "INVALID_MERCHANT_ID");
            var merchant = input.MerchantId.Trim();
            BillingActor.Require(Regex.IsMatch(merchant, "^[A-Za-z0-9_-]{1,100}$", RegexOptions.CultureInvariant), 400, "INVALID_MERCHANT_ID");
            var current = await storeMerchantStore.CurrentAsync(scope.Type, scope.Id, channel.PaymentChannelId, ct);
            BillingActor.Require(current?.MerchantCredentialId == input.ExpectedVersion, 409, "MERCHANT_CONFIGURATION_CHANGED");
            // Keys cannot be reused for a different merchant account. Empty fields preserve the same account only.
            var needsOldKeys = string.IsNullOrEmpty(input.ApiKey) || string.IsNullOrEmpty(input.ChecksumKey);
            var old = current?.MerchantId == merchant && needsOldKeys ? cipher.Unprotect(current) : new MerchantSecrets();
            MerchantSecrets secrets = new()
            {
                ApiKey = RequiredKey(input.ApiKey, old.ApiKey, 256),
                ChecksumKey = RequiredKey(input.ChecksumKey, old.ChecksumKey, 256)
            };
            var credential = new MerchantCredential
            {
                MerchantCredentialId = Guid.NewGuid(),
                ScopeType = scope.Type,
                ScopeId = scope.Id,
                PaymentChannelId = channel.PaymentChannelId,
                ProviderCode = channel.ProviderCode,
                MerchantId = merchant,
                IsCurrent = true,
                CreatedAt = clock.GetUtcNow()
            };
            if (scope.Type == "TENANT")
            {
                var config = current?.MerchantId == merchant && current.TenantPaymentConfigurationId is { } configId ? await storeMerchantReceivingStore.ConfigurationAsync(configId, scope.Id, ct) : null;
                if (config is null)
                {
                    config = new()
                    {
                        TenantPaymentConfigurationId = Guid.NewGuid(),
                        TenantId = scope.Id,
                        PaymentChannelId = channel.PaymentChannelId,
                        DestinationType = DestinationType.MERCHANT_ACCOUNT,
                        VerificationMethod = VerificationMethod.WEBHOOK,
                        Status = ActiveStatus.INACTIVE,
                        CreatedAt = credential.CreatedAt
                    };
                    storeMerchantStore.Add(config);
                }

                config.DestinationReference = merchant;
                config.SecretReference = MerchantReferences.Of(credential.MerchantCredentialId);
                config.UpdatedAt = credential.CreatedAt;
                credential.TenantPaymentConfigurationId = config.TenantPaymentConfigurationId;
            }

            saved = secrets;
            provider = channel.ProviderCode;
            var encrypted = cipher.Protect(secrets, credential);
            credential.CredentialCiphertext = encrypted.Ciphertext;
            credential.CredentialKeyVersion = encrypted.KeyVersion;
            if (current is not null)
            {
                current.IsCurrent = false;
                await storeMerchantStore.SaveAsync(ct);
            }

            storeMerchantStore.Add(credential);
            await storeMerchantStore.SaveAsync(ct);
            return await ViewAsync(channel.PaymentChannelId, credential, request.TenantId, ct);
        }, ct);
        // After commit: the provider call must not hold the scope transaction, and its failure keeps the saved keys.
        return view with
        {
            WebhookStatus = await RegisterWebhook(provider, view.MerchantId!, saved!, ct)
        };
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

    private static string RequiredKey(string? input, string? previous, int max)
    {
        var value = string.IsNullOrEmpty(input) ? previous : input;
        BillingActor.Require(!string.IsNullOrWhiteSpace(value) && value.Length <= max && !value.Any(char.IsControl), 400, "MERCHANT_CREDENTIAL_REQUIRED");
        return value!;
    }

    private Task<string> RegisterWebhook(PaymentProvider provider, string merchant, MerchantSecrets keys, CancellationToken ct) => webhooks?.RegisterAsync(provider, merchant, keys, ct) ?? Task.FromResult(WebhookRegistration.NotConfigured);
}

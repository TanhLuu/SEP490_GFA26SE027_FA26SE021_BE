using BizConnect.BillingPayment.Infrastructure.External;
using BizConnect.BillingPayment.Application.Features.MerchantConfiguration;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;
public sealed class PaymentDestinationTests
{
    [Theory, Trait("Category", "CleanupRegression")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Checkout_binds_only_the_selected_tenants_merchant(bool sameTenant)
    {
        var tenant = Guid.NewGuid();
        var configId = Guid.NewGuid();
        var id = Guid.NewGuid();
        var credential = new MerchantCredential
        {
            MerchantCredentialId = id,
            ProviderCode = PaymentProvider.PAYOS,
            ScopeType = "TENANT",
            ScopeId = sameTenant ? tenant : Guid.NewGuid(),
            TenantPaymentConfigurationId = configId,
            MerchantId = "CLIENT"
        };
        var(source, setup) = Stub<IMerchantCredentialSource>.Create();
        setup.On(nameof(IMerchantCredentialSource.FindAsync), _ => Task.FromResult<MerchantCredential?>(credential));
        var service = new PaymentDestinations(new Ledger(), new PayOsRuntime(), source);
        var intent = new PaymentIntent
        {
            DestinationReferenceSnapshot = "CLIENT"
        };
        var config = new TenantPaymentConfiguration
        {
            TenantPaymentConfigurationId = configId,
            TenantId = tenant
        };
        if (sameTenant)
        {
            await service.BindSnapshotAsync(intent, MerchantReferences.Of(id), config, tenant, PaymentProvider.PAYOS, default);
            Assert.Equal(id, intent.MerchantCredentialId);
        }
        else
        {
            var error = await Assert.ThrowsAsync<BillingException>(() => service.BindSnapshotAsync(intent, MerchantReferences.Of(id), config, tenant, PaymentProvider.PAYOS, default));
            Assert.Equal("PAYMENT_DESTINATION_UNAVAILABLE", error.Code);
            Assert.Null(intent.MerchantCredentialId);
        }
    }

    [Fact, Trait("Category", "CleanupRegression")]
    public async Task Legacy_tenant_reference_still_requires_authoritative_scope_validation()
    {
        var tenant = Guid.NewGuid();
        var called = false;
        var(source, setup) = Stub<IMerchantCredentialSource>.Create();
        setup.On(nameof(IMerchantCredentialSource.AuthorizeLegacyTenantAsync), args =>
        {
            Assert.Equal(tenant, args[2]);
            called = true;
            return Task.FromException(new BillingException(422, "TENANT_MERCHANT_SCOPE_NOT_CONFIGURED"));
        });
        var service = new PaymentDestinations(new Ledger(), new PayOsRuntime(), source);
        var error = await Assert.ThrowsAsync<BillingException>(() => service.BindSnapshotAsync(new(), "vault://legacy/tenant", new TenantPaymentConfiguration(), tenant, PaymentProvider.PAYOS, default));
        Assert.True(called);
        Assert.Equal("TENANT_MERCHANT_SCOPE_NOT_CONFIGURED", error.Code);
    }
}

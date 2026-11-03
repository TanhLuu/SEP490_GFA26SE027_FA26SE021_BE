using BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations;
using BizConnect.BillingPayment.Application.Features.ChargeRules;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;

namespace BizConnect.BillingPayment.Application.Common;
public static class BillingConfigurationRules
{
    public static void PageAndStatus(int page, int size, ActiveStatus? status)
    {
        Require(page > 0 && page <= 100000 && size is> 0 and <= 100, 400, "INVALID_PAGINATION");
        Require(status is null || Enum.IsDefined(status.Value), 400, "INVALID_STATUS");
    }

    public static void Price(decimal amount)
    {
        Require(ConfigurationRules.PayableAmount(amount), 400, "INVALID_AMOUNT");
    }

    public static ChargeRuleView View(ChargeRule r) => new(r.ChargeRuleId, r.TenantId, r.ChargeType, r.SourceRefId, r.Amount, r.BillingCycle, r.EffectiveFrom, r.EffectiveTo, r.Status, r.CreatedAt);
    public static TenantConfigurationView View(TenantPaymentConfiguration c) => new(c.TenantPaymentConfigurationId, c.TenantId, c.PaymentChannelId, c.DestinationType, c.DestinationReference, c.SecretReference is not null, c.VerificationMethod, c.IsDefault, c.Status, c.CreatedAt, c.UpdatedAt);
    public static void Metadata(string destination, string? reference, VerificationMethod method)
    {
        Require(ConfigurationRules.Destination(destination), 400, "INVALID_DESTINATION_REFERENCE");
        Require(reference is null || ConfigurationRules.SecretReference(reference), 400, "INVALID_SECRET_REFERENCE");
        Require(ConfigurationRules.Verification(method), 400, "INVALID_VERIFICATION_METHOD");
    }
}

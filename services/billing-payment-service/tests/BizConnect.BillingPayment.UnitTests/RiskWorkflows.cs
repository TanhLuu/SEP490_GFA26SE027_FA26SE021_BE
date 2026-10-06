using Xunit;
namespace BizConnect.BillingPayment.UnitTests;

public sealed class RiskWorkflows
{
    [Fact] public void U1_FinancialLifecycle()
    {
        new InvoiceRulesTests().PartyAndSnapshotRules_EnforceAllThreeProductFlowsAndServerTotals();
        new InvoiceRulesTests().Lifecycle_AllowsOnlyApprovedTransitionsAndProtectsIssuedSnapshots();
        new InvoiceRulesTests().TimestampAndServiceScope_AreExplicitAndDoNotDependOnCallerHeaders();
        new PaymentPolicyTests().Collection_UsesRemainingVndAndRejectsClosedFractionalAndUnsupportedAmounts();
        new PaymentPolicyTests().PaymentAuthority_IsVerifiedPayerOrScopedReaderNeverCustomOrSpoofedTenant();
    }
    [Fact] public async System.Threading.Tasks.Task U2_ChargeRulePolicy()
    {
        new ConfigurationRulesTests().EffectivePeriodsAndMetadata_EnforceControlledFinancialContract();
        new ConfigurationRulesTests().ActorScope_RequiresVerifiedSystemAssociationContext();
        await new DependencyInjectionTests().AddApplication_PreservesExistingRegistrations();
    }
    [Fact] public async System.Threading.Tasks.Task U3_CryptographyAndTransport()
    {
        new FinancialPolicyTests().RefundCanonicalization_UsesOfficialOrderInvariantUtf8AndStableIdentities();
        await new FinancialPolicyTests().ExternalSecretResolver_IsExactReferenceFailClosedAndRedacted();
        new MoMoProtocolTests().CanonicalHmac_StableUtf8SignatureRejectsModifiedFieldsMissingValuesAndWrongKeys();
        await new MoMoProtocolTests().ProductionHttpAdapter_SignsCreateQueryVerifiesCreateResponseAndIpnUsingControlledHttp();
        await new MoMoProtocolTests().ProviderFailure_SanitizesNetworkTimeoutMalformedJsonAndHonorsCancellation();
        await new MoMoProtocolTests().RuntimeConfiguration_RequiresExternalSecretsAndHttpsCallbacksAndRejectsArbitraryProviderEndpoint();
        await new ServiceAuthenticationTests().RealRs256Verifier_EnforcesIssuerAudienceSignatureAlgorithmLifetimeAndFailClosedKeyConfiguration();
        await new UserIdentityAssertions().ValidateLocalJwtAndLiveIamAuthority();
    }
    [Fact] public void U4_RefundReconciliation()
    {
        new FinancialPolicyTests().RefundValidation_AuthorityAmountsAndCollectedPaymentAreRequired();
        new FinancialPolicyTests().ReconciliationMatching_RequiresIdentityAmountAndBothSides();
    }
    [Fact] public void U5_MessagingReminderPolicy()
    {
        new DeliveryRulesTests().Envelope_PreservesEightFieldsAndRejectsMalformedOrOversizedContracts();
        new DeliveryRulesTests().Backoff_IsBoundedAndLegacyMetadataDoesNotBreakRecovery();
        new DeliveryRulesTests().Reminder_RequiresOutstandingStatusBalanceAndReachedSchedule();
        new DeliveryRulesTests().ScheduledWindow_UsesUtcGridAndStableBatchIdWithoutInventingCadence();
        new RabbitMqPolicyTests().Options_RequireExternalSecretsTlsAndExactInboundIdentityBindings();
        new RabbitMqPolicyTests().Envelope_MapsPersistentPropertiesAndRejectsUntrustedOrMalformedBrokerInput();
        new RabbitMqPolicyTests().Configuration_InvalidValuesFailClosedWithoutLeakingOrInventingDefaults();
    }
}

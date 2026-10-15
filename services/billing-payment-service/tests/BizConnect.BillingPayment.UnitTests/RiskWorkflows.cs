using Xunit;
namespace BizConnect.BillingPayment.UnitTests;

public sealed class RiskWorkflows
{
    [Fact] public void U1_FinancialLifecycle()
    {
        new InvoiceRulesTests().PartyAndSnapshotRules_EnforceAllThreeProductFlowsAndServerTotals();
        new InvoiceRulesTests().Lifecycle_AllowsOnlyApprovedTransitionsAndProtectsIssuedSnapshots();
        new InvoiceRulesTests().TimestampAndServiceScope_AreExplicitAndDoNotDependOnCallerHeaders();
        new PaymentPolicyTests().Collection_UsesRemainingAmountAndRejectsClosedFractionalAndUnsupportedAmounts();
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
        await new FinancialPolicyTests().ExternalSecretResolver_IsExactReferenceFailClosedAndRedacted();
        await new ServiceAuthenticationTests().RealRs256Verifier_EnforcesIssuerAudienceSignatureAlgorithmLifetimeAndFailClosedKeyConfiguration();
        await new UserIdentityAssertions().ValidateLocalJwtAndLiveIamAuthority();
    }
    [Fact] public void U4_Receipts()
    {
        new FinancialPolicyTests().ReceiptPayment_RequiresVerifiedCollectedPayment();
    }
    [Fact] public void U5_MessagingReminderPolicy()
    {
        new DeliveryRulesTests().Envelope_PreservesEightFieldsAndRejectsMalformedOrOversizedContracts();
        new DeliveryRulesTests().Backoff_IsBoundedAndLegacyMetadataDoesNotBreakRecovery();
        new DeliveryRulesTests().Reminder_RequiresOutstandingStatusBalanceAndReachedSchedule();
    }
}

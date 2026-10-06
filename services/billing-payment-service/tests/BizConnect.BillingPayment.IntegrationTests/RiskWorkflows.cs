using Xunit;
namespace BizConnect.BillingPayment.IntegrationTests;
[Collection("PostgreSQL")]
public sealed class RiskWorkflows(PostgreSqlFixture fixture)
{
    [Fact] public async System.Threading.Tasks.Task I1_PostgreSqlFrozenSchema()
    {
        await new PersistenceTests(fixture).InitialSchema_ExactShapeAndConstraints_RollbackAndReapply();
        await new PersistenceTests(fixture).MoMoOnlyAndFinancialPartyRules_RejectUnsupportedValuesAndInvalidAmounts();
        await new PersistenceTests(fixture).IdempotencyAndDestinationIndexes_RejectDuplicatesAllowNullReferences();
        await new PersistenceTests(fixture).ProviderEventsAndInboxOutbox_RoundTripJsonAndProtectFinancialReferences();
        await new PersistenceTests(fixture).InvoiceVersion_AdvancesOnUpdatesAndRejectsStaleWriter();
    }
    [Fact] public async System.Threading.Tasks.Task I10_RefundRacesAndOverRefund()
    {
        await new FinancialLifecycleTests(fixture).Refund_RequestIdempotencyReservationsAndAuthorizationAcrossHosts();
        await new FinancialLifecycleTests(fixture).Refund_ExecuteRaceCallsProviderOnceRejectsInvalidCorrelationAndFinalFailure();
        await new FinancialLifecycleTests(fixture).Refund_RecoveryCommitFailureRollsBackMoneyHistoryAndOutbox();
    }
    [Fact] public async System.Threading.Tasks.Task I11_ReconciliationReminderOperations()
    {
        await new DeliveryOperationsTests(fixture).RecoveryApi_RequiresSystemPlatformSuperAdminAndOnlyRetriesFailedRows();
        await new DeliveryOperationsTests(fixture).RecoverySwaggerAndRuntimeIdentityRemainFailClosedWithoutHeaderBypass();
        await new DeliveryOperationsTests(fixture).Readiness_TracksDatabaseAndEnabledBrokerWhileLivenessStaysIndependent();
        await new DeliveryOperationsTests(fixture).Workers_DefaultDisabledEnabledRunInvalidConfigAndGracefulStopAreSafe();
        await new FinancialLifecycleTests(fixture).Reconciliation_CleanBatchConcurrentRetryClosesWithoutFinancialMutation();
        await new FinancialLifecycleTests(fixture).Reconciliation_MismatchMissingSidesStayNeedReviewWithoutBlindRepair();
        await new FinancialLifecycleTests(fixture).Reconciliation_InvalidUnresolvedAndUnauthorizedRequestsFailSafely();
        await new HealthTests().Health_ReturnsOk_WithoutDatabaseConnection();
        await new ReminderDeliveryTests(fixture).Reminder_StatusBalanceAndTimingMatrixEnqueuesOnlyOutstandingOccurrences();
        await new ReminderDeliveryTests(fixture).Reminder_TwoInstancesAndRetryCreateOneLogicalOverdueEvent();
        await new ReminderDeliveryTests(fixture).Reminder_SaveFailureRollsBackScheduleAndOutboxThenRetrySucceeds();
        await new ScaffoldTests().DevelopmentSwagger_ExposesConfigurationInvoiceAndMoMoApis_WithoutDatabaseOrProvider();
        await new ScheduledReconciliationTests(fixture).Scheduler_UsesExistingAlgorithmAndDatabaseLockForOneLogicalWindowAcrossInstances();
        await new ScheduledReconciliationTests(fixture).Scheduler_ProviderOutageRetriesOpenBatchAcrossWindowAndMismatchNeedsReviewWithoutRepair();
    }
    [Fact] public async System.Threading.Tasks.Task I2_ConfigurationAndServiceAuthority()
    {
        await new ConfigurationWorkflowTests(fixture).DevelopmentSeed_IsGatedDeterministicConcurrentAndNonDestructive();
        await new ConfigurationWorkflowTests(fixture).ChargeRules_ValidateFilterHistoryAndConcurrentOverlap();
        await new ConfigurationWorkflowTests(fixture).TenantConfigurations_ValidateSafeMetadataAndAtomicDefaults();
        await new ConfigurationWorkflowTests(fixture).Authorization_FailsClosedScopesResourcesAndRejectsMassAssignment();
        await new ConfigurationWorkflowTests(fixture).MoMoDescriptor_ContainsOnlyExternalReferencesAndNoExecution();
        await new MembershipFeePolicyTests(fixture).PolicyAuthorization_UsesRealJwtNarrowScopeTenantRestrictionAndPreservesPublicUserBoundary();
        await new MembershipFeePolicyTests(fixture).PolicyResolution_FiltersAtServerUtcMinimizesResponseAndNeverWritesFinancialFacts();
        await new MembershipFeePolicyTests(fixture).MultipleApplicableRules_FailClosedWithConflictAndNoFinancialSideEffects();
        await new ServiceBoundaryTests(fixture).InternalApis_ValidateRealServiceTokensNarrowPermissionsAndTenantScopeWhileDefaultRuntimeFailsClosed();
    }
    [Fact] public async System.Threading.Tasks.Task I3_InvoiceSourceIdempotency()
    {
        await new PlatformSourceAssertions(fixture).Trusted_source_is_scoped_immutable_and_uses_separate_key();
        await new InvoiceWorkflowTests(fixture).MembershipContract_ResolvesSnapshotRetriesAndConflictsWithoutDuplicatingFacts();
        await new InvoiceWorkflowTests(fixture).ConcurrentSourceRetries_AcrossIndependentHostsCreateExactlyOneInvoice();
        await new InvoiceWorkflowTests(fixture).MissingAmbiguousPricesAndInjectedAfterSqlFailure_DoNotLeaveFinancialRecords();
    }
    [Fact] public async System.Threading.Tasks.Task I4_InvoiceLifecycleAuthorization()
    {
        await new InvoiceWorkflowTests(fixture).LifecycleActions_WriteAtomicHistoryEventsProtectVersionsAndPaidFacts();
        await new InvoiceWorkflowTests(fixture).InvoiceApiAuthorization_IsScopedAndInternalEndpointRequiresVerifiedService();
        await new InvoiceWorkflowTests(fixture).DraftAdministration_ValidatesTotalsPreservesCreationHistoryAndIssuesMembershipEvent();
    }
    [Fact] public async System.Threading.Tasks.Task I5_PaymentLaunchAndQuery()
    {
        await new PaymentWorkflowTests(fixture).PaymentLaunch_PreservesUnpaidInvoiceUsesSnapshotAndIdempotentRequestAcrossHosts();
        await new PaymentWorkflowTests(fixture).PaymentAccess_RejectsOverridesForeignScopesMissingConfigurationAndClosedInvoicesWithoutCallingProvider();
        await new PaymentWorkflowTests(fixture).UncertainCreate_QueryRecoversWithoutAnotherCreateOrRedirectFinancialAuthority();
        await new PaymentWorkflowTests(fixture).VerifiedTerminalFailure_CannotBeRewrittenAsSuccessAndQueryMismatchDoesNotPay();
        await new PaymentWorkflowTests(fixture).PlatformAndEventDestinations_UseAuthoritativePayeeAndPlatformNeverUsesTenantConfiguration();
    }
    [Fact] public async System.Threading.Tasks.Task I6_VerifiedPartialFullSettlement()
    {
        await new PaymentWorkflowTests(fixture).SignedIpn_SettlesAtomicallyAndDuplicateReplayLeavesOneFinancialTransitionAndSafeEvent();
        await new PaymentWorkflowTests(fixture).InvalidIpn_SignatureAmountPartnerRequestAndMalformedFieldsCannotMutateMoney();
        await new PaymentWorkflowTests(fixture).PartialPayment_UsesExactVerifiedOutstandingAttemptThenNewIntentCollectsOnlyRemaining();
    }
    [Fact] public async System.Threading.Tasks.Task I7_PaymentRacesReplayRollback()
    {
        await new PaymentWorkflowTests(fixture).ConcurrentIpn_AcrossIndependentHostsAppliesOneTransactionAllocationHistoryAndOutbox();
        await new PaymentWorkflowTests(fixture).ConcurrentQueryAndIpn_UsesCommittedStateInsteadOfStaleSnapshot();
        await new PaymentWorkflowTests(fixture).DuplicateProviderTransaction_OnDifferentIntentAndOverpaymentNeverDoubleAllocates();
        await new PaymentWorkflowTests(fixture).SettlementFailure_AfterSqlBeforeCommitRollsBackAllFinancialRecordsAndAllowsSafeRetry();
    }
    [Fact] public async System.Threading.Tasks.Task I8_ReceiptReadAndUserBoundary()
    {
        await new FinancialLifecycleTests(fixture).Receipt_IssuesOnceAcrossHostsValidatesPaymentAndPreservesHistory();
        await new FinancialLifecycleTests(fixture).ReceiptAndRefund_RejectPendingAndForeignInvoiceCorrelation();
        await new FinancialLifecycleTests(fixture).Phase5SwaggerAndRuntimeAuth_AreProtectedWithoutBypass();
        await new UserBoundaryAssertions(fixture).ProductionUserAdapterUsesLiveIamAndNeverIdentityHeaders();
    }
    [Fact] public async System.Threading.Tasks.Task I9_RefundLifecycleRecovery()
    {
        await new FinancialLifecycleTests(fixture).Refund_PartialThenFullKeepsGrossCollectionReceiptAndAtomicEvents();
        await new FinancialLifecycleTests(fixture).Refund_TimeoutRecoversSameProviderIdentityWithoutSecondExecute();
        await new FinancialLifecycleTests(fixture).Refund_RejectAndInvalidRequestsDoNotCallProvider();
    }
}
[Collection("RabbitMQ"), Trait("Category", "RealBroker")]
public sealed class BrokerRiskWorkflows(PostgreSqlFixture fixture, RabbitMqFixture broker)
{
    [Fact] public async System.Threading.Tasks.Task R1_RealBrokerPublishInbox()
    {
        await new InboxDeliveryTests(fixture).Inbox_ProcessesAtomicallyAndDeduplicatesReorderedJsonWithoutSecondMutation();
        await new InboxDeliveryTests(fixture).Inbox_UnexpectedProducerVersionTypeAndMalformedEnvelopeNeverExecuteHandler();
        await new InboxDeliveryTests(fixture).Inbox_HandlerFailureRollsBackBusinessMutationAndRetriesSameMessageSafely();
        await new InboxDeliveryTests(fixture).Inbox_TwoContextsDeliverDuplicateOnlyOnceAndCancellationRollsBack();
        await new InboxDeliveryTests(fixture).Inbox_RetryLimitAndControlledRecoveryRetainEventAndRejectMissingHandler();
        await new RabbitMqDeliveryTests(fixture, broker).PaidOutbox_RealConfirmPreservesCompanyV1EnvelopeAndPersistentProperties();
        await new RabbitMqDeliveryTests(fixture, broker).UnroutableMandatory_RealReturnDoesNotMarkPublishedAndRetainsRetryIdentity();
        await new RabbitMqDeliveryTests(fixture, broker).Reminder_EligibleDueInvoiceReachesRealBrokerWithoutNotificationOrFinancialMutation();
        await new RabbitMqDeliveryTests(fixture, broker).Inbox_ManualAckWaitsForCommitAndDuplicateRealDeliveriesMutateOnlyOnce();
        await new RabbitMqDeliveryTests(fixture, broker).Inbox_PoisonWrongProducerTypeVersionAndMalformedEnvelopeDeadLetterWithoutMutation();
        await new RabbitMqDeliveryTests(fixture, broker).Inbox_DurableFailureAckTransfersToBoundedApplicationRetryAndRecoversAfterAdapterRestart();
        await new RabbitMqDeliveryTests(fixture, broker).Inbox_BeforeDurableIntakeFailureHasOneDelayedRedeliveryThenInspectableDlq();
        await new RabbitMqDeliveryTests(fixture, broker).ValidatedUserId_NativeBrokerRejectsForgedAuthenticatedPublisherIdentity();
    }
    [Fact] public async System.Threading.Tasks.Task R2_RealBrokerOutageClaimsRecovery()
    {
        await new OutboxDeliveryTests(fixture).Publisher_AcknowledgementPreservesCompanyPaidV1AndSkipsPublishedRows();
        await new OutboxDeliveryTests(fixture).Publisher_OutageBackoffExhaustionAndAdminRecoveryKeepOriginalIdentity();
        await new OutboxDeliveryTests(fixture).Publisher_MultipleContextsClaimOnceWhileAcknowledgementIsPending();
        await new OutboxDeliveryTests(fixture).Publisher_CrashAfterAcknowledgementReplaysSameUuidWithoutExactlyOnceClaim();
        await new OutboxDeliveryTests(fixture).Publisher_PoisonAndDeferredRowsDoNotStarveLaterValidRows();
        await new OutboxDeliveryTests(fixture).Publisher_UnconfiguredTimeoutAndCancellationFailSafely();
        await new RabbitMqDeliveryTests(fixture, broker).BrokerOutage_RetrySameUuidAndReadinessRecoverAfterRealNodeRestart();
        await new RabbitMqDeliveryTests(fixture, broker).ConcurrentPublishers_PostgreSqlSkipLockedDistributesRealBrokerMessagesWithoutLoss();
        await new RabbitMqDeliveryTests(fixture, broker).CrashAfterRealConfirm_PostgreSqlRollbackReplaysSameEventIdAtLeastOnce();
    }
}

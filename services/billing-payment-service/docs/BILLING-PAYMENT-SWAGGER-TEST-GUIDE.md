# Billing & Payment — Swagger Test Guide

Development:https://localhost:5600/swagger;JSON /swagger/v1/swagger.json. Actual41paths45operations;ProductionUI/JSON404. Manual authorized calls require external IAM public trust and verified live identity. No test handle/X-Role bypass. Use `iamScopeType/iamScopeId` selectors;AA TENANT/ownUUID,BO COMPANY/ownUUID,SA PLATFORM/noUUID. Query selectors choose context only,not authority.

Anonymous/invalid401;foreign/forbidden403;unknown ID404;invalid/unknown fields400;state/version/idempotency conflict409;missing financial configuration/unsupported amount422;missing trust or dependency503. Keep logical source/clientRequestId/refundId when retrying;never infer PAID from redirect. OnlyMOMO;no manual/provider selection.

## All45 operations

Each row is one current operation;grouped acceptance/negative/rollback procedures and exact evidence are in F01–F11 of the self-contained master. For every protected route also test anonymous,foreign scope,CUSTOM/header spoof,missing trust and valid scoped identity. Read routes must not change financial facts.

|Method|Route|Positive and negative checks|
|---|---|---|
|POST|`/api/billing/charge-rules`|Own AA:valid create/read/update/state;adjacent effective dates pass,overlap/invalidfinancialtype rejected,history immutable,foreign/CUSTOM403. F02.|
|GET|`/api/billing/charge-rules`|Own AA:valid create/read/update/state;adjacent effective dates pass,overlap/invalidfinancialtype rejected,history immutable,foreign/CUSTOM403. F02.|
|GET|`/api/billing/charge-rules/{id}`|Own AA:valid create/read/update/state;adjacent effective dates pass,overlap/invalidfinancialtype rejected,history immutable,foreign/CUSTOM403. F02.|
|PUT|`/api/billing/charge-rules/{id}`|Own AA:valid create/read/update/state;adjacent effective dates pass,overlap/invalidfinancialtype rejected,history immutable,foreign/CUSTOM403. F02.|
|POST|`/api/billing/charge-rules/{id}/activate`|Own AA:valid create/read/update/state;adjacent effective dates pass,overlap/invalidfinancialtype rejected,history immutable,foreign/CUSTOM403. F02.|
|POST|`/api/billing/charge-rules/{id}/deactivate`|Own AA:valid create/read/update/state;adjacent effective dates pass,overlap/invalidfinancialtype rejected,history immutable,foreign/CUSTOM403. F02.|
|POST|`/api/billing/operations/outbox/{eventId}/retry`|SA PLATFORM only:FAILED+recoverable204,sameUUID;missing404,pending/published/poison/nohandler409;no markPUBLISHED. F09/F10.|
|POST|`/api/billing/operations/inbox/{eventId}/retry`|SA PLATFORM only:FAILED+recoverable204,sameUUID;missing404,pending/published/poison/nohandler409;no markPUBLISHED. F09/F10.|
|GET|`/api/billing/invoices/{invoiceId}/transactions`|Entitledscoped history,pagination;foreign403,no financial mutation or secrets. F07.|
|POST|`/api/billing/invoices/{invoiceId}/transactions/{transactionId}/receipt`|Successful exact invoice/transaction only;parallel oneReceipt;entitledread;pending/foreign rejected;originalpayment/history unchanged;objectKeynull no PDF. F07.|
|GET|`/api/billing/receipts/{id}`|Successful exact invoice/transaction only;parallel oneReceipt;entitledread;pending/foreign rejected;originalpayment/history unchanged;objectKeynull no PDF. F07.|
|GET|`/api/billing/invoices/{invoiceId}/receipts`|Successful exact invoice/transaction only;parallel oneReceipt;entitledread;pending/foreign rejected;originalpayment/history unchanged;objectKeynull no PDF. F07.|
|POST|`/api/billing/invoices/{invoiceId}/transactions/{transactionId}/refunds`|Privileged AAownTenant/SAPlatformsubscription;refundId idempotency,amount/reason/reservation,state;parallel no overrefund/secondexecute;timeout Query stableidentity;partial/full accounting;wrongactor/correlation denied. Read entitledscope. F08.|
|GET|`/api/billing/refunds/{id}`|Privileged AAownTenant/SAPlatformsubscription;refundId idempotency,amount/reason/reservation,state;parallel no overrefund/secondexecute;timeout Query stableidentity;partial/full accounting;wrongactor/correlation denied. Read entitledscope. F08.|
|GET|`/api/billing/invoices/{invoiceId}/refunds`|Privileged AAownTenant/SAPlatformsubscription;refundId idempotency,amount/reason/reservation,state;parallel no overrefund/secondexecute;timeout Query stableidentity;partial/full accounting;wrongactor/correlation denied. Read entitledscope. F08.|
|POST|`/api/billing/refunds/{id}/approve`|Privileged AAownTenant/SAPlatformsubscription;refundId idempotency,amount/reason/reservation,state;parallel no overrefund/secondexecute;timeout Query stableidentity;partial/full accounting;wrongactor/correlation denied. Read entitledscope. F08.|
|POST|`/api/billing/refunds/{id}/reject`|Privileged AAownTenant/SAPlatformsubscription;refundId idempotency,amount/reason/reservation,state;parallel no overrefund/secondexecute;timeout Query stableidentity;partial/full accounting;wrongactor/correlation denied. Read entitledscope. F08.|
|POST|`/api/billing/refunds/{id}/execute`|Privileged AAownTenant/SAPlatformsubscription;refundId idempotency,amount/reason/reservation,state;parallel no overrefund/secondexecute;timeout Query stableidentity;partial/full accounting;wrongactor/correlation denied. Read entitledscope. F08.|
|POST|`/api/billing/refunds/{id}/refresh`|Privileged AAownTenant/SAPlatformsubscription;refundId idempotency,amount/reason/reservation,state;parallel no overrefund/secondexecute;timeout Query stableidentity;partial/full accounting;wrongactor/correlation denied. Read entitledscope. F08.|
|POST|`/api/billing/reconciliations`|SA PLATFORM only:valid ≤31day/≤500intent interval;match closes,missing/mismatch NEED_REVIEW,unknown OPEN;concurrent stablebatch;no blind financial repair. F09.|
|GET|`/api/billing/reconciliations/{id}`|SA PLATFORM only:valid ≤31day/≤500intent interval;match closes,missing/mismatch NEED_REVIEW,unknown OPEN;concurrent stablebatch;no blind financial repair. F09.|
|POST|`/api/billing/reconciliations/{id}/run`|SA PLATFORM only:valid ≤31day/≤500intent interval;match closes,missing/mismatch NEED_REVIEW,unknown OPEN;concurrent stablebatch;no blind financial repair. F09.|
|POST|`/api/billing/reconciliations/{id}/close`|SA PLATFORM only:valid ≤31day/≤500intent interval;match closes,missing/mismatch NEED_REVIEW,unknown OPEN;concurrent stablebatch;no blind financial repair. F09.|
|GET|`/api/billing/invoices`|Invoice readsSA/AAonly,BO403;state actionsAAownTenantonly:immutableissuedsnapshot/currentversion;issue DRAFT,overdue/void only allowedstates;stale/paid/foreign rejected;history+Outbox atomic. F04.|
|GET|`/api/billing/invoices/{id}`|Invoice readsSA/AAonly,BO403;state actionsAAownTenantonly:immutableissuedsnapshot/currentversion;issue DRAFT,overdue/void only allowedstates;stale/paid/foreign rejected;history+Outbox atomic. F04.|
|GET|`/api/billing/invoices/by-source/{sourceType}/{sourceId}`|Invoice readsSA/AAonly,BO403;state actionsAAownTenantonly:immutableissuedsnapshot/currentversion;issue DRAFT,overdue/void only allowedstates;stale/paid/foreign rejected;history+Outbox atomic. F04.|
|POST|`/api/billing/invoices/{id}/issue`|Invoice readsSA/AAonly,BO403;state actionsAAownTenantonly:immutableissuedsnapshot/currentversion;issue DRAFT,overdue/void only allowedstates;stale/paid/foreign rejected;history+Outbox atomic. F04.|
|POST|`/api/billing/invoices/{id}/void`|Invoice readsSA/AAonly,BO403;state actionsAAownTenantonly:immutableissuedsnapshot/currentversion;issue DRAFT,overdue/void only allowedstates;stale/paid/foreign rejected;history+Outbox atomic. F04.|
|POST|`/api/billing/invoices/{id}/mark-overdue`|Invoice readsSA/AAonly,BO403;state actionsAAownTenantonly:immutableissuedsnapshot/currentversion;issue DRAFT,overdue/void only allowedstates;stale/paid/foreign rejected;history+Outbox atomic. F04.|
|GET|`/api/internal/billing/membership-fee-invoices/by-source/{sourceId}`|Company service create/read only:5-field source contract,new201/retry200,snapshot retained,conflicting409,missingprice422,parallel one source;wrongscope/user403. F03.|
|POST|`/api/internal/billing/membership-fee-invoices`|Company service create/read only:5-field source contract,new201/retry200,snapshot retained,conflicting409,missingprice422,parallel one source;wrongscope/user403. F03.|
|GET|`/api/internal/billing/membership-fee-policy`|Company service policy.read only:0=false,1=true/ruleID,>1=409;exactTenant+tier/no extra or duplicate query;no financial writes. F02.|
|POST|`/api/billing/momo/ipn`|Anonymous provider route:signed exactresult accepted;altered/missing signature,amount/partner/order/request mismatch denied;duplicate/race/rollback no second money. Use controlled tests,not fabricated real callback. F06.|
|GET|`/api/billing/payment-channels`|SA/AA catalog exactlyMOMO;BO/CUSTOM403;no execution/secrets. F02.|
|POST|`/api/billing/invoices/{invoiceId}/payment-intents`|POSTinitiation:correctpayer/clientRequestId only;remaining serverderived,parallel oneCreate. Read/refresh entitledscope;uncertain Query sameorder,invalidcorrelation no money;closed/override/foreign denied. F05/F06.|
|GET|`/api/billing/payment-intents/{id}`|POSTinitiation:correctpayer/clientRequestId only;remaining serverderived,parallel oneCreate. Read/refresh entitledscope;uncertain Query sameorder,invalidcorrelation no money;closed/override/foreign denied. F05/F06.|
|POST|`/api/billing/payment-intents/{id}/refresh`|POSTinitiation:correctpayer/clientRequestId only;remaining serverderived,parallel oneCreate. Read/refresh entitledscope;uncertain Query sameorder,invalidcorrelation no money;closed/override/foreign denied. F05/F06.|
|GET|`/api/system/info`|Public system metadata,no financial secret or authority;noDB needed.|
|POST|`/api/billing/tenant-payment-configurations`|Own AA:active MOMO/valid opaque metadata;preserve omitted secretReference,safe response;race defaults leaves one;invaliddestination/channel/body denied. F02.|
|GET|`/api/billing/tenant-payment-configurations`|Own AA:active MOMO/valid opaque metadata;preserve omitted secretReference,safe response;race defaults leaves one;invaliddestination/channel/body denied. F02.|
|GET|`/api/billing/tenant-payment-configurations/{id}`|Own AA:active MOMO/valid opaque metadata;preserve omitted secretReference,safe response;race defaults leaves one;invaliddestination/channel/body denied. F02.|
|PUT|`/api/billing/tenant-payment-configurations/{id}`|Own AA:active MOMO/valid opaque metadata;preserve omitted secretReference,safe response;race defaults leaves one;invaliddestination/channel/body denied. F02.|
|POST|`/api/billing/tenant-payment-configurations/{id}/activate`|Own AA:active MOMO/valid opaque metadata;preserve omitted secretReference,safe response;race defaults leaves one;invaliddestination/channel/body denied. F02.|
|POST|`/api/billing/tenant-payment-configurations/{id}/deactivate`|Own AA:active MOMO/valid opaque metadata;preserve omitted secretReference,safe response;race defaults leaves one;invaliddestination/channel/body denied. F02.|
|POST|`/api/billing/tenant-payment-configurations/{id}/default`|Own AA:active MOMO/valid opaque metadata;preserve omitted secretReference,safe response;race defaults leaves one;invaliddestination/channel/body denied. F02.|

## Minimal bodies and sequence

Source v1 (backend only):membershipFeeObligationId,tenantId,companyId,membershipTierId,dueAt. InvoiceAction:version,reason. Payment initiation:clientRequestId only. RefundRequest:refundId,amount,reason. Reconciliation:batchId,periodStart,periodEnd. ChargeRule:tenantId,chargeType,sourceRefId,amount,currency,billingCycle,effectiveFrom,effectiveTo;only product-enum values in Swagger. Configuration must never accept raw MoMo credentials. Copy actual DTO schema,not arbitrary money/status fields.

Sequence:AA configure own rule/receiving metadata→trusted Company policy/create→entitled user invoice read→correctpayer paymentintent→verified providerresult/Query→invoice/history→receipt→privileged refund/recovery→SA reconciliation/recovery. Invalid auth/scope/body/state/version/idempotency/provider/race/rollback variants are grouped in masterF02–F11;not every variant is a separate runner discovery.

/health200 liveness;/health/readyDB/enabledbroker readiness200 or503,recovery200;not Swagger business operations. Broker requires internal ports and real tests,not public publisher API. No actual production Inbox handler is invented. PUBLISHED confirms routed broker acceptance,not consumer/email delivery;ReminderTRIGGERED=enqueued.

Automated19=5Unit+14Integration/System;formal16=5Unit+11nonUnit. Production IAM verifier uses real RS256+uncached scoped calls with controlled HTTP tests;external manual trust setup remains required. Normal provider tests are controlled,not public MoMo calls. **MOMO SANDBOX NOT EXECUTED — SAFE CREDENTIALS/TRANSACTION UNAVAILABLE.** No UAT/external production evidence. [Master result/procedures](testing/BILLING-PAYMENT-TEST-REPORT-SOURCE.md),[Runbook](BILLING-PAYMENT-RUNBOOK.md).

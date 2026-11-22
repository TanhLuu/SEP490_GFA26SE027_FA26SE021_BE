# Business membership package changes — 28/10/2026

The Company service owns these operations. Gateway prefix `/company-membership`;
base route `/api/companies/{companyId}/memberships/{membershipId}/package-subscriptions`.
Every route rechecks the authenticated Business owner of the exact company and membership.

| Method and suffix | Request | Behavior |
|---|---|---|
| POST base | `{packageVersionId,clientRequestId}` | Initial purchase; an effective paid membership must use renew/change-plan |
| GET `/renewal-preview` | — | `{subscriptionId,currentConfiguration,renewalConfiguration,startsAt,endsAt,priceChanged,benefitsChanged}` |
| POST `/renew` | `{expectedPackageVersionId,expectedSubscriptionId,clientRequestId}` | Same package, latest sellable version; detects changed preview; dates fixed at purchase like AA renewal |
| POST `/change-plan` | `{packageVersionId,clientRequestId,acceptRemainingTimeLoss:true}` | Different version, effective active membership required; replaces current term only after verified payment |
| POST `/{subscriptionId}/activate-now` | `{acceptRemainingTimeLoss:true}` | Applies the earliest prepaid term now; no new invoice or payment |

Purchase/renew/change return `{purchase:{subscription,packageVersion},invoiceProvisioningStatus,warnings}`.
Warnings contain `{fieldName,name,used,targetLimit}` when current usage exceeds the new package limit.
Usage is retained across immediate changes; monthly counters are not reset.
Subscriptions add `operation: PURCHASE|RENEW|CHANGE_PLAN` and nullable `replacedAt`.
The original paid dates/invoice of the replaced term remain for history; effective entitlement,
restore, scheduled activation and AI readers exclude replaced terms. Historical audit windows end at `replacedAt`.
Membership summaries add `currentTermStartsAt`/`currentTermEndsAt`; `endsAt` still means total paid coverage.

New requests in both Business–AA and AA–SA expire after **24 hours**. Existing issued Business
invoices retain `dueAt`. Platform invoice outbox payloads now freeze `paymentDueAt`; older
payloads missing it retain the original 14-day deadline, including cancellation retries.
Existing invoices are not repriced, redated or cancelled by migration.

A pending purchase or future paid term blocks another purchase. Prepaid terms may be applied
now only after explicit loss-of-remaining-time consent and current Billing PAID correlation.
The earliest prepaid term is selected first. If older data contains several prepaid terms,
later terms are rescheduled consecutively using their original paid version/cycle, without
another charge. This rescheduling occurs only when the buyer explicitly applies the term,
never during migration. Replayed purchase/payment/apply requests do not add another paid cycle.

`reconcile` checks current Billing PAID/VOID evidence and can recover either missed event.
Cancelling remains restricted to an unpaid request; Billing must close checkout and confirm no
collected funds before the purchase is voided. No refund or conversion of remaining time is added.

Database changes: add `operation` (default `PURCHASE`, also used by legacy generic purchases)
and nullable `replaced_at` to Company `MembershipPackageSubscription` in public and each existing
association schema. Two CHECK constraints validate these fields. No tables or existing paid data
are deleted. SQL must be reviewed before deployment.

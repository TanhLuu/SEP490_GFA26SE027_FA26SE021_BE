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

Purchase/renew/change return `{purchase:{subscription,packageVersion},invoiceProvisioningStatus,warnings}`.
Warnings contain `{fieldName,name,used,targetLimit}` when the B2B posts still open exceed the new package limit;
those posts stay open and no new one can be opened until the count is back under the limit.
Monthly counters (AI questions, connection and meeting requests) restart at the start of each paid term
and on the first day of each calendar month in Vietnam time. An early renewal restarts them only when its term begins.
Subscriptions add `operation: PURCHASE|RENEW|CHANGE_PLAN` and nullable `replacedAt`.
The original paid dates/invoice of the replaced term remain for history; effective entitlement,
restore, scheduled activation and AI readers exclude replaced terms. Historical audit windows end at `replacedAt`.
Membership summaries add `currentTermStartsAt`/`currentTermEndsAt`; `endsAt` still means total paid coverage.

New requests in both Business–AA and AA–SA expire after **1 hour** (2 hours until 23/12/2026). Existing issued Business
invoices retain `dueAt`. Platform invoice outbox payloads now freeze `paymentDueAt`; older
payloads missing it retain the original 14-day deadline, including cancellation retries.
Existing invoices are not repriced, redated or cancelled by migration.

A pending purchase or future paid term blocks another purchase. A prepaid term starts by itself
when the current term ends; a business cannot apply it earlier. Replayed purchase/payment
requests do not add another paid cycle.

`reconcile` checks current Billing PAID/VOID evidence and can recover either missed event.
Cancelling remains restricted to an unpaid request; Billing must close checkout and confirm no
collected funds before the purchase is voided. No refund or conversion of remaining time is added.

Database changes: add `operation` (default `PURCHASE`, also used by legacy generic purchases)
and nullable `replaced_at` to Company `MembershipPackageSubscription` in public and each existing
association schema. Two CHECK constraints validate these fields. No tables or existing paid data
are deleted. SQL must be reviewed before deployment.

## Rules since 23/12/2026

- A purchase that ends unpaid gives back the earlier state: a member whose paid coverage is over is
  `EXPIRED` again and holds no member seat; a member who never paid stays `PENDING_FEE`; a running term is untouched.
- A change of plan paid after the old term ran out applies the new package and sets the member `ACTIVE`.
- A renewal paid while the member or the company is suspended starts at the later of the old end and the
  restore time, so the paid period is not spent during the suspension. Several such terms follow each other.
  A member who left is never brought back by a payment.
- Every package has a price, so it needs an association payout account in use (`ACTIVE` in Billing). Without one a
  new package is saved `INACTIVE`, activating it returns 409 `PAYOUT_ACCOUNT_REQUIRED`, and purchase/renew/change
  return 409 `TENANT_PAYMENT_CONFIGURATION_NOT_AVAILABLE` before an invoice is created.
- A package code already used by another package of the same association returns 409 `PACKAGE_CODE_ALREADY_EXISTS`.
- `B2B_NETWORKING` is a core feature like `MEMBERSHIP_ACTIVATION`: every platform plan includes it, also plans saved
  without it, and the Super Admin cannot switch it off for one association.
- A platform plan has no sale window to choose any more: a saved configuration is on sale at once, and `status` is the
  only way to stop selling it. Buyers keep a plan taken off sale until their term ends, but cannot renew it.

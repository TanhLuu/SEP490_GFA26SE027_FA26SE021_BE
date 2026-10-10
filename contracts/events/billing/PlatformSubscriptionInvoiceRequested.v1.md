# PlatformSubscriptionInvoiceRequested v1

Producer: PlatformTenant. Intended consumer: BillingPayment. Event type:
`platform.v1.PlatformSubscriptionInvoiceRequested`; Outbox PayloadVersion = 1.

Subscription creation and invoice-request Outbox insertion commit in the same transaction.
This covers INITIAL approval, RENEW and CHANGE_PLAN. There is no frontend-supplied amount.
The selected immutable PlanVersion supplies amount and billing period. No currency selection or currency field is part of the current contract.

| Field | Type | Rule |
|---|---|---|
| eventId | UUID | Stable delivery/deduplication identity |
| tenantId | UUID | Subscription owner |
| subscriptionId | UUID | Exact term to invoice |
| planVersionId | UUID | Selected immutable price snapshot |
| amount | decimal | Nonnegative snapshot price |
| billingPeriod | string | MONTHLY, QUARTERLY, YEARLY |
| operation | string | INITIAL, RENEW, CHANGE_PLAN |
| startsAt | timestamp | Planned term start; initial activation may shift this |
| endsAt | timestamp | Planned exclusive end |
| occurredAt | timestamp | UTC creation time |

Billing must deduplicate by eventId and subscriptionId, own invoice/payment verification,
and return the existing `billing.v1.PlatformSubscriptionPaymentVerified` contract with
the exact tenantId/subscriptionId/invoiceId. The invoice UUID is unique per subscription
within PlatformTenant. Same eventId with changed payload is a conflict, not a retry.

Future-term verified payment records readiness only; PlatformTenant owns activation
at the planned start. An already-cancelled or closed subscription rejects a new payment
application and requires Billing reconciliation; it does not imply a refund occurred.

Delivery is at-least-once once a transport is integrated. The current repository has
no Billing publisher/consumer implementation. Billing requests remain PENDING and
the IAM dispatcher excludes them before batching. Unknown event types also remain
unpublished. Do not mark either class successful without actual delivery.

Cancellation in Phase 7 is platform subscription state only. No refund, invoice voiding,
payment-provider operation or reconciliation engine is implemented. These require a
separate Billing contract/transport agreement. Before connecting delayed delivery,
agree how Billing checks cancelled term intents and resolves stale invoice requests.

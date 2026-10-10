# Amount-only financial contract

The current system has one implicit monetary denomination. Clients, service calls,
events and financial reports send numeric amounts without a currency selection or
currency field. Amount precision, supported payment limits and all lifecycle,
authorization, source identity, signature and idempotency rules remain enforced.

- ChargeRuleCreate / ChargeRuleUpdate: omit currency; amount remains required.
- ChargeRuleView, InvoiceResultV1, PaymentIntentView, InvoicePaymentView and
  TransactionView: no currency property.
- PlatformSubscriptionInvoiceRequestV1 and PlatformSubscriptionInvoiceRequested:
  amount plus the existing source identifiers, period, operation and timestamps.
- MembershipFeeInvoiceIssuedV1 and reminder payloads: no currency property.
- Insights OwnerMetric, InsightMetric and MetricRow: no currency property. Amount
  snapshots aggregate verified allocations within the same tenant and period.
- Web/Mobile show numeric amounts without a currency selector, code or symbol.

`RemoveCurrencyFields` drops only the four financial currency columns.
`RemoveMetricCurrency` drops the metric currency column and its check constraint,
and rebuilds the metric unique index without currency. Both migrations reject
legacy non-VND values; metric duplicates are rejected rather than deleted or merged.
Remaining column values and financial rows are preserved.

Existing snapshot IDs are retained: Insights locates replayed snapshots by their
natural tenant/metric/dimension/period key, preserving stale/replay/conflict rules.
Removed protobuf fields reserve their old numbers and names; they are not reused.
Existing serialized event payloads can retain the removed legacy property; current
typed readers ignore it and do not produce it in new messages. Historical migration
files are preserved.

Deploy the owner services and consumers together and apply migrations before
starting the new binaries. Older binaries expecting the dropped columns must be
stopped and replaced. This change does not configure or contact a payment provider.

namespace BizConnect.BillingPayment.Domain.Enums;

// Canonical values are persisted as strings; MoMo is the only approved provider.
public enum ChargeType { MEMBERSHIP_FEE, EVENT_FEE }
public enum BillingCycle { ONE_TIME, MONTHLY, YEARLY, TERM }
public enum ActiveStatus { ACTIVE, INACTIVE }
public enum PayerType { TENANT, COMPANY }
public enum PayeeType { PLATFORM, TENANT }
public enum InvoiceSourceType { PLATFORM_SUBSCRIPTION, MEMBERSHIP_FEE, EVENT_FEE }
public enum InvoiceStatus { DRAFT, ISSUED, PARTIALLY_PAID, PAID, OVERDUE, VOID, REFUNDED }
public enum ActorType { SYSTEM, ACCOUNT, PROVIDER }
public enum PaymentProvider { MOMO }
public enum PaymentChannelType { ONLINE_GATEWAY }
public enum DestinationType { MERCHANT_ACCOUNT }
public enum VerificationMethod { WEBHOOK, PROVIDER_API }
public enum PaymentIntentStatus { CREATED, PENDING, SUCCEEDED, FAILED, CANCELLED, EXPIRED }
public enum TransactionType { PAYMENT, REFUND }
public enum PaymentTransactionStatus { PENDING, SUCCEEDED, FAILED, REVERSED }
public enum WebhookStatus { RECEIVED, PROCESSED, REJECTED, FAILED }
public enum RefundStatus { REQUESTED, APPROVED, PROCESSING, SUCCEEDED, FAILED, REJECTED }
public enum ReconciliationStatus { OPEN, MATCHED, NEED_REVIEW, CLOSED }
public enum MatchStatus { MATCHED, MISSING_SYSTEM, MISSING_PROVIDER, AMOUNT_MISMATCH }
public enum ReminderType { UPCOMING_DUE, DUE, OVERDUE }
public enum ReminderStatus { SCHEDULED, TRIGGERED, CANCELLED }
public enum InboxStatus { PENDING, PROCESSED, FAILED }
public enum OutboxStatus { PENDING, PUBLISHED, FAILED }
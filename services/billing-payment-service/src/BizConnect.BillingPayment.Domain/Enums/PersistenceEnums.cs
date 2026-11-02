

namespace BizConnect.BillingPayment.Domain.Enums;

// Canonical values are persisted as strings; the only payment provider is PayOS.
public enum ChargeType { MEMBERSHIP_FEE, EVENT_FEE }
public enum BillingCycle { ONE_TIME, MONTHLY, YEARLY, TERM }
public enum ActiveStatus { ACTIVE, INACTIVE }
public enum PayerType { TENANT, COMPANY }
public enum PayeeType { PLATFORM, TENANT }
public enum InvoiceSourceType { PLATFORM_SUBSCRIPTION, MEMBERSHIP_FEE, EVENT_FEE }
public enum InvoiceStatus { DRAFT = 0, ISSUED = 1, PAID = 3, VOID = 4 }
public enum ActorType { SYSTEM, ACCOUNT, PROVIDER }
public enum PaymentProvider { PAYOS }
public enum PaymentChannelType { ONLINE_GATEWAY }
public enum DestinationType { MERCHANT_ACCOUNT }
public enum VerificationMethod { WEBHOOK, PROVIDER_API }
public enum PaymentIntentStatus { CREATED, PENDING, SUCCEEDED, FAILED, CANCELLED, EXPIRED }
public enum TransactionType { PAYMENT }
public enum PaymentTransactionStatus { PENDING, SUCCEEDED, FAILED, REVERSED }
public enum WebhookStatus { RECEIVED, PROCESSED, REJECTED, FAILED }
public enum InboxStatus { PENDING, PROCESSED, FAILED }
public enum OutboxStatus { PENDING, PUBLISHED, FAILED }

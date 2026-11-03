

namespace BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
public sealed record VerifiedPaymentResult(Guid EventId, Guid TenantId, Guid SubscriptionId, Guid BillingInvoiceId, string TenantStatus, string SubscriptionStatus, bool WasDuplicateEvent, bool WasAlreadyHandled);

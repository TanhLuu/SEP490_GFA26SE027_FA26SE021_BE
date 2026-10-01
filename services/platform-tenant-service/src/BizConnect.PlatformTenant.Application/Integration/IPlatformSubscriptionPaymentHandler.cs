namespace BizConnect.PlatformTenant.Application.Integration;

public interface IPlatformSubscriptionPaymentHandler
{
    Task<VerifiedPaymentResult> HandleAsync(
        PlatformSubscriptionPaymentVerified payment,
        CancellationToken cancellationToken);
}

using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
namespace BizConnect.BillingPayment.Application.Features.PayoutAccounts;
public sealed class PayoutAccountActions(IBillingActor actor)
{
    public void Authorize(Guid? tenant)
    {
        if (tenant is { } id) { actor.Association(id); return; }
        var user = actor.Identity;
        BillingActor.Require(user is not null, 401, "UNAUTHENTICATED");
        BillingActor.Require(user!.RoleKind == "SYSTEM" && user.RoleCode == "SUPER_ADMIN" && user.ScopeType == "PLATFORM" && user.ScopeId is null, 403, "MERCHANT_ADMINISTRATION_FORBIDDEN");
    }
    public static PayoutAccountView View(PayoutAccount? account) => new(account?.PayoutAccountId, account?.MerchantId, account?.CredentialCiphertext.Length > 0, account?.Status, account?.Version, account?.UpdatedAt);
}

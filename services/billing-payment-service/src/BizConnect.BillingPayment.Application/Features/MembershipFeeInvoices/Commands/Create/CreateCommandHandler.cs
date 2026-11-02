using BizConnect.BillingPayment.Application.Features.Invoices;
using MediatR;
using BizConnect.BillingPayment.Application.IntegrationEvents;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;
using static BizConnect.BillingPayment.Application.Features.Invoices.InvoiceUseCaseRules;

namespace BizConnect.BillingPayment.Application.Features.MembershipFeeInvoices.Commands.Create;
public sealed class CreateCommandHandler(IInvoiceStore storeInvoiceStore, IInvoiceSourceStore storeInvoiceSourceStore, IBillingServiceActor serviceActor, TimeProvider clock) : IRequestHandler<CreateCommand, MembershipFeeInvoiceOutcome>
{
    public Task<MembershipFeeInvoiceOutcome> Handle(CreateCommand command, CancellationToken ct)
    {
        var request = command.Request;
        serviceActor.MembershipCaller(request.TenantId);
        Require(request.MembershipFeeObligationId != Guid.Empty && request.CompanyId != Guid.Empty && request.MembershipPackageId != Guid.Empty && request.DueAt != default, 400, "INVALID_MEMBERSHIP_FEE_REQUEST");
        var due = InvoiceRules.Utc(request.DueAt);
        var discount = request.DiscountAmount ?? 0m;
        // A promotion is part of a package-version price snapshot only; legacy ChargeRule obligations never carry one.
        Require(discount == 0m && request.DiscountDescription is null && request.PromotionId is null || discount > 0m && request.PackageVersionId is not null && request.Amount is { } listed && discount < listed && decimal.Round(discount, 2) == discount && !string.IsNullOrWhiteSpace(request.DiscountDescription) && request.DiscountDescription.Length <= 200 && request.PromotionId is { } promotion && promotion != Guid.Empty, 400, "INVALID_MEMBERSHIP_DISCOUNT");
        return storeInvoiceSourceStore.InSourceTransactionAsync<MembershipFeeInvoiceOutcome>(InvoiceSourceType.MEMBERSHIP_FEE, request.MembershipFeeObligationId, request.TenantId, async () =>
        {
            // Check the original obligation before price resolution. Retry returns the immutable original snapshot,
            // even if the active pricing period changed. Never silently reprice or recreate a VOID/paid obligation.
            var existing = await storeInvoiceSourceStore.BySourceAsync(InvoiceSourceType.MEMBERSHIP_FEE, request.MembershipFeeObligationId, null, ct);
            Require(existing.Count <= 1, 409, "INVOICE_SOURCE_INVARIANT_VIOLATION");
            if (existing.Count == 1)
            {
                var invoice = existing[0];
                var lines = await storeInvoiceStore.LinesAsync(invoice.InvoiceId, ct);
                Require(invoice.TenantId == request.TenantId && invoice.PayerType == PayerType.COMPANY && invoice.PayerId == request.CompanyId && invoice.PayeeType == PayeeType.TENANT && invoice.PayeeId == request.TenantId && invoice.DueAt == due && lines.Count == 1 && lines[0].DescriptionSnapshot == MembershipDescription(request.MembershipPackageId) && ((request.PackageVersionId is null && lines[0].SourceType == "CHARGE_RULE") || (request.PackageVersionId is not null && lines[0].SourceType == "MEMBERSHIP_PACKAGE_VERSION" && lines[0].SourceId == request.PackageVersionId && lines[0].Amount == request.Amount)) && lines[0].SourceId is not null && lines[0].SourceId != Guid.Empty && lines[0].Quantity == 1 && lines[0].UnitPrice == lines[0].Amount && lines[0].Amount > 0 && invoice.Subtotal == lines[0].Amount && invoice.DiscountAmount == discount && invoice.DiscountDescription == request.DiscountDescription && invoice.DiscountSourceId == request.PromotionId && invoice.TotalAmount == invoice.Subtotal - invoice.DiscountAmount, 409, "SOURCE_IDEMPOTENCY_CONFLICT");
                return new(false, View(invoice));
            }

            var now = InvoiceRules.Utc(clock.GetUtcNow());
            decimal amount;
            Guid priceSource;
            string priceSourceType;
            if (request.PackageVersionId is { } versionId)
            {
                Require(versionId != Guid.Empty && request.Amount is { } offered && ConfigurationRules.Amount(offered) && request.BillingCycle is "MONTHLY" or "YEARLY", 400, "INVALID_MEMBERSHIP_PACKAGE_PRICE");
                amount = request.Amount!.Value;
                priceSource = versionId;
                priceSourceType = "MEMBERSHIP_PACKAGE_VERSION";
            }
            else
            {
                // Legacy obligations retain their original Billing ChargeRule price and invoice identity.
                var prices = await storeInvoiceSourceStore.EffectiveMembershipRulesAsync(request.TenantId, request.MembershipPackageId, now, ct);
                Require(prices.Count > 0, 422, "MEMBERSHIP_CHARGE_RULE_NOT_AVAILABLE");
                Require(prices.Count == 1, 409, "AMBIGUOUS_MEMBERSHIP_CHARGE_RULE");
                Require(ConfigurationRules.Amount(prices[0].Amount), 422, "INVALID_MEMBERSHIP_PRICE");
                amount = prices[0].Amount;
                priceSource = prices[0].ChargeRuleId;
                priceSourceType = "CHARGE_RULE";
            }

            var draft = Policy(() => InvoiceRules.CreateDraft(InvoiceSourceType.MEMBERSHIP_FEE, request.MembershipFeeObligationId, new(request.TenantId, PayerType.COMPANY, request.CompanyId, PayeeType.TENANT, request.TenantId), [new(MembershipDescription(request.MembershipPackageId), 1, amount, priceSourceType, priceSource)], due, now, ActorType.SYSTEM, null, discount > 0m ? new InvoiceDiscount(discount, request.DiscountDescription!, request.PromotionId!.Value) : null));
            var issued = Policy(() => InvoiceRules.Transition(draft.Invoice, InvoiceStatus.ISSUED, 0, now, ActorType.SYSTEM, null, "Membership Fee obligation issued"));
            storeInvoiceSourceStore.AddInvoice(draft.Invoice, draft.Lines, draft.InitialHistory);
            storeInvoiceStore.AddHistory(issued);
            // Initial issuance has exactly one source-specific event. Generic status events accompany later actions.
            storeInvoiceStore.AddEvent(InvoiceEvents.Issued(draft.Invoice));
            await storeInvoiceStore.SaveAsync(ct);
            return new(true, View(draft.Invoice));
        }, ct);
    }
}

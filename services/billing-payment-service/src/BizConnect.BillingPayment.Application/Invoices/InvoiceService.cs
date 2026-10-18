using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Configuration.BillingActor;

namespace BizConnect.BillingPayment.Application.Invoices;

public sealed class InvoiceService(IInvoiceStore store, IBillingActor actor, BillingServiceActor serviceActor, TimeProvider clock,
    BizConnect.BillingPayment.Application.Payments.PaymentService? payments = null)
{
    public static InvoiceResultV1 View(Invoice invoice) => new(invoice.InvoiceId, invoice.InvoiceNumber, invoice.TenantId, invoice.SourceType, invoice.SourceId,
        invoice.PayerType, invoice.PayerId, invoice.PayeeType, invoice.PayeeId, invoice.Subtotal, invoice.TotalAmount,
        invoice.PaidAmount, invoice.Status, invoice.IssuedAt, invoice.DueAt, invoice.Version, invoice.DiscountAmount, invoice.DiscountDescription, invoice.PaidAt);
    private static string MembershipDescription(Guid package) => $"Membership Fee for package {package:D}";
    private static T Policy<T>(Func<T> action)
    {
        try { return action(); }
        catch (InvoicePolicyException e) { throw new BillingException(e.IsConflict ? 409 : 400, e.Code); }
    }
    private Guid? ReadScope(Guid? requested)
    {
        Require(requested is null || requested != Guid.Empty, 400, "INVALID_TENANT_ID");
        var identity = actor.Identity; Require(identity is not null, 401, "UNAUTHENTICATED");
        if (identity!.RoleKind == "SYSTEM" && identity.RoleCode == "SUPER_ADMIN" && identity.ScopeType == "PLATFORM") return requested;
        Require(identity.RoleKind == "SYSTEM" && identity.RoleCode == "ASSOCIATION_ADMIN" && identity.ScopeType == "TENANT" &&
            identity.ScopeId is not null && identity.ScopeId != Guid.Empty && (requested is null || requested == identity.ScopeId), 403, "INVOICE_READ_FORBIDDEN");
        return identity.ScopeId;
    }
    public Task<MembershipFeeInvoiceOutcome> CreateMembershipAsync(MembershipFeeInvoiceRequestV1 request, CancellationToken ct)
    {
        serviceActor.MembershipCaller(request.TenantId);
        Require(request.MembershipFeeObligationId != Guid.Empty && request.CompanyId != Guid.Empty && request.MembershipPackageId != Guid.Empty &&
            request.DueAt != default, 400, "INVALID_MEMBERSHIP_FEE_REQUEST");
        var due = InvoiceRules.Utc(request.DueAt);
        var discount = request.DiscountAmount ?? 0m;
        // A promotion is part of a package-version price snapshot only; legacy ChargeRule obligations never carry one.
        Require(discount == 0m && request.DiscountDescription is null && request.PromotionId is null ||
            discount > 0m && request.PackageVersionId is not null && request.Amount is { } listed && discount < listed &&
            decimal.Round(discount, 2) == discount && !string.IsNullOrWhiteSpace(request.DiscountDescription) &&
            request.DiscountDescription.Length <= 200 && request.PromotionId is { } promotion && promotion != Guid.Empty,
            400, "INVALID_MEMBERSHIP_DISCOUNT");
        return store.InSourceTransactionAsync<MembershipFeeInvoiceOutcome>(InvoiceSourceType.MEMBERSHIP_FEE, request.MembershipFeeObligationId, request.TenantId, async () =>
        {
            // Check the original obligation before price resolution. Retry returns the immutable original snapshot,
            // even if the active pricing period changed. Never silently reprice or recreate a VOID/paid obligation.
            var existing = await store.BySourceAsync(InvoiceSourceType.MEMBERSHIP_FEE, request.MembershipFeeObligationId, null, ct);
            Require(existing.Count <= 1, 409, "INVOICE_SOURCE_INVARIANT_VIOLATION");
            if (existing.Count == 1)
            {
                var invoice = existing[0]; var lines = await store.LinesAsync(invoice.InvoiceId, ct);
                Require(invoice.TenantId == request.TenantId && invoice.PayerType == PayerType.COMPANY && invoice.PayerId == request.CompanyId &&
                    invoice.PayeeType == PayeeType.TENANT && invoice.PayeeId == request.TenantId && invoice.DueAt == due &&
                    lines.Count == 1 && lines[0].DescriptionSnapshot == MembershipDescription(request.MembershipPackageId) &&
                    ((request.PackageVersionId is null && lines[0].SourceType == "CHARGE_RULE") ||
                     (request.PackageVersionId is not null && lines[0].SourceType == "MEMBERSHIP_PACKAGE_VERSION" &&
                      lines[0].SourceId == request.PackageVersionId && lines[0].Amount == request.Amount)) &&
                    lines[0].SourceId is not null && lines[0].SourceId != Guid.Empty &&
                    lines[0].Quantity == 1 && lines[0].UnitPrice == lines[0].Amount && lines[0].Amount > 0 &&
                    invoice.Subtotal == lines[0].Amount && invoice.DiscountAmount == discount &&
                    invoice.DiscountDescription == request.DiscountDescription && invoice.DiscountSourceId == request.PromotionId &&
                    invoice.TotalAmount == invoice.Subtotal - invoice.DiscountAmount,
                    409, "SOURCE_IDEMPOTENCY_CONFLICT");
                return new(false, View(invoice));
            }
            var now = InvoiceRules.Utc(clock.GetUtcNow());
            decimal amount;
            Guid priceSource;
            string priceSourceType;
            if (request.PackageVersionId is { } versionId)
            {
                Require(versionId != Guid.Empty && request.Amount is { } offered && ConfigurationRules.Amount(offered)
                    && request.BillingCycle is "MONTHLY" or "YEARLY", 400, "INVALID_MEMBERSHIP_PACKAGE_PRICE");
                amount = request.Amount!.Value; priceSource = versionId; priceSourceType = "MEMBERSHIP_PACKAGE_VERSION";
            }
            else
            {
                // Legacy obligations retain their original Billing ChargeRule price and invoice identity.
                var prices = await store.EffectiveMembershipRulesAsync(request.TenantId, request.MembershipPackageId, now, ct);
                Require(prices.Count > 0, 422, "MEMBERSHIP_CHARGE_RULE_NOT_AVAILABLE");
                Require(prices.Count == 1, 409, "AMBIGUOUS_MEMBERSHIP_CHARGE_RULE");
                Require(ConfigurationRules.Amount(prices[0].Amount), 422, "INVALID_MEMBERSHIP_PRICE");
                amount = prices[0].Amount; priceSource = prices[0].ChargeRuleId; priceSourceType = "CHARGE_RULE";
            }
            var draft = Policy(() => InvoiceRules.CreateDraft(InvoiceSourceType.MEMBERSHIP_FEE, request.MembershipFeeObligationId,
                new(request.TenantId, PayerType.COMPANY, request.CompanyId, PayeeType.TENANT, request.TenantId),
                [new(MembershipDescription(request.MembershipPackageId), 1, amount, priceSourceType, priceSource)],
                due, now, ActorType.SYSTEM, null,
                discount > 0m ? new InvoiceDiscount(discount, request.DiscountDescription!, request.PromotionId!.Value) : null));
            var issued = Policy(() => InvoiceRules.Transition(draft.Invoice, InvoiceStatus.ISSUED, 0, now, ActorType.SYSTEM, null, "Membership Fee obligation issued"));
            store.AddInvoice(draft.Invoice, draft.Lines, draft.InitialHistory); store.AddHistory(issued);
            // Initial issuance has exactly one source-specific event. Generic status events accompany later actions.
            store.AddEvent(InvoiceEvents.Issued(draft.Invoice));
            await store.SaveAsync(ct);
            return new(true, View(draft.Invoice));
        }, ct);
    }
    public Task<MembershipFeeInvoiceOutcome> CreatePlatformAsync(PlatformSubscriptionInvoiceRequestV1 request, CancellationToken ct)
    {
        serviceActor.PlatformCaller(request.TenantId, "billing.platform-subscription.create");
        Require(request.SubscriptionId != Guid.Empty && request.PlanVersionId != Guid.Empty && request.DueAt != default
            && ConfigurationRules.Amount(request.Amount)
            && request.BillingPeriod is "MONTHLY" or "YEARLY"
            && request.Operation is "INITIAL" or "RENEW" or "CHANGE_PLAN", 400, "INVALID_PLATFORM_SUBSCRIPTION_REQUEST");
        var due = InvoiceRules.Utc(request.DueAt);
        var description = $"Platform {request.Operation} {request.BillingPeriod}; PlanVersion {request.PlanVersionId:D}";
        return store.InSourceTransactionAsync<MembershipFeeInvoiceOutcome>(InvoiceSourceType.PLATFORM_SUBSCRIPTION, request.SubscriptionId, request.TenantId, async () =>
        {
            var existing = await store.BySourceAsync(InvoiceSourceType.PLATFORM_SUBSCRIPTION, request.SubscriptionId, null, ct);
            Require(existing.Count <= 1, 409, "INVOICE_SOURCE_INVARIANT_VIOLATION");
            if (existing.Count == 1)
            {
                var invoice = existing[0]; var lines = await store.LinesAsync(invoice.InvoiceId, ct);
                Require(invoice.TenantId == request.TenantId && invoice.PayerType == PayerType.TENANT && invoice.PayerId == request.TenantId
                    && invoice.PayeeType == PayeeType.PLATFORM && invoice.PayeeId == null && invoice.DueAt == due
                    && invoice.TotalAmount == request.Amount && invoice.Subtotal == request.Amount
                    && lines.Count == 1 && lines[0].SourceType == "PLATFORM_PLAN_VERSION" && lines[0].SourceId == request.PlanVersionId
                    && lines[0].DescriptionSnapshot == description && lines[0].Quantity == 1 && lines[0].UnitPrice == request.Amount
                    && lines[0].Amount == request.Amount, 409, "SOURCE_IDEMPOTENCY_CONFLICT");
                return new(false, View(invoice));
            }
            var now = InvoiceRules.Utc(clock.GetUtcNow());
            var draft = Policy(() => InvoiceRules.CreateDraft(InvoiceSourceType.PLATFORM_SUBSCRIPTION, request.SubscriptionId,
                new(request.TenantId, PayerType.TENANT, request.TenantId, PayeeType.PLATFORM, null),
                [new(description, 1, request.Amount, "PLATFORM_PLAN_VERSION", request.PlanVersionId)], due, now, ActorType.SYSTEM, null));
            var issued = Policy(() => InvoiceRules.Transition(draft.Invoice, InvoiceStatus.ISSUED, 0, now, ActorType.SYSTEM, null, "Platform subscription issued"));
            store.AddInvoice(draft.Invoice, draft.Lines, draft.InitialHistory); store.AddHistory(issued);
            store.AddEvent(InvoiceEvents.Changed(draft.Invoice, issued));
            await store.SaveAsync(ct);
            return new(true, View(draft.Invoice));
        }, ct);
    }
    public async Task<InvoiceDetail> PlatformSourceAsync(Guid source, Guid tenant, CancellationToken ct)
    {
        serviceActor.PlatformCaller(tenant, "billing.platform-subscription.read");
        Require(source != Guid.Empty, 400, "INVALID_SOURCE_ID");
        var rows = await store.BySourceAsync(InvoiceSourceType.PLATFORM_SUBSCRIPTION, source, tenant, ct);
        Require(rows.Count <= 1, 409, "INVOICE_SOURCE_INVARIANT_VIOLATION");
        return await Detail(rows.SingleOrDefault() ?? throw new BillingException(404, "INVOICE_NOT_FOUND"), ct);
    }
    private async Task<InvoiceDetail> Detail(Invoice invoice, CancellationToken ct)
    {
        var lines = await store.LinesAsync(invoice.InvoiceId, ct); var history = await store.HistoryAsync(invoice.InvoiceId, ct);
        return new(View(invoice), lines.Select(x => new InvoiceLineView(x.InvoiceLineId, x.DescriptionSnapshot, x.Quantity, x.UnitPrice, x.Amount, x.SourceType, x.SourceId)).ToArray(),
            history.Select(x => new InvoiceHistoryView(x.InvoiceStatusHistoryId, x.FromStatus, x.ToStatus, x.Reason, x.ChangedByType, x.ChangedById, x.ChangedAt)).ToArray());
    }
    public async Task<InvoiceDetail> ServiceSourceAsync(Guid source, Guid tenant, CancellationToken ct)
    {
        serviceActor.MembershipCaller(tenant, "billing.membership-fee.read");
        BillingActor.Require(source != Guid.Empty, 400, "INVALID_SOURCE_ID");
        var rows = await store.BySourceAsync(InvoiceSourceType.MEMBERSHIP_FEE, source, tenant, ct);
        BillingActor.Require(rows.Count <= 1, 409, "INVOICE_SOURCE_INVARIANT_VIOLATION");
        var invoice = rows.SingleOrDefault() ?? throw new BillingException(404, "INVOICE_NOT_FOUND");
        return await Detail(invoice, ct);
    }
    public async Task<InvoiceDetail> GetAsync(Guid id, Guid? tenant, CancellationToken ct)
    {
        var scope = ReadScope(tenant); var invoice = await store.ByIdAsync(id, scope, ct) ?? throw new BillingException(404, "INVOICE_NOT_FOUND");
        return await Detail(invoice, ct);
    }
    public async Task<InvoiceDetail> SourceAsync(InvoiceSourceType type, Guid source, Guid? tenant, CancellationToken ct)
    {
        var scope = ReadScope(tenant); Require(Enum.IsDefined(type) && source != Guid.Empty, 400, "INVALID_INVOICE_SOURCE");
        var matches = await store.BySourceAsync(type, source, scope, ct);
        Require(matches.Count <= 1, 409, "INVOICE_SOURCE_INVARIANT_VIOLATION");
        if (matches.Count == 0) throw new BillingException(404, "INVOICE_NOT_FOUND");
        return await Detail(matches[0], ct);
    }
    public async Task<Page<InvoiceResultV1>> ListAsync(InvoiceQuery query, CancellationToken ct)
    {
        Guid? scope;
        var identity = actor.Identity;
        if (identity is { RoleKind: "SYSTEM", RoleCode: "BUSINESS_OWNER", ScopeType: "COMPANY", ScopeId: { } company }
            && company != Guid.Empty)
        {
            // Historical payer access does not depend on current membership of the receiving association.
            Require(query.TenantId != Guid.Empty, 400, "INVALID_TENANT_ID");
            Require((query.PayerType is null || query.PayerType == PayerType.COMPANY) &&
                (query.PayerId is null || query.PayerId == company), 403, "INVOICE_READ_FORBIDDEN");
            scope = query.TenantId;
            query = new InvoiceQuery { TenantId = query.TenantId, SourceType = query.SourceType, SourceId = query.SourceId,
                PayerType = PayerType.COMPANY, PayerId = company, Status = query.Status, PaidFromDate = query.PaidFromDate,
                PaidToDate = query.PaidToDate, Page = query.Page, PageSize = query.PageSize };
        }
        else scope = ReadScope(query.TenantId);
        Require(query.PaidFromDate.HasValue == query.PaidToDate.HasValue, 400, "INVALID_REVENUE_PERIOD");
        if (query.PaidFromDate is { } from && query.PaidToDate is { } to) RevenuePeriod.Range(from, to);
        Require(query.Page is > 0 and <= 100000 && query.PageSize is > 0 and <= 100, 400, "INVALID_PAGINATION");
        Require((query.SourceType is null || Enum.IsDefined(query.SourceType.Value)) && (query.PayerType is null || Enum.IsDefined(query.PayerType.Value)) &&
            (query.Status is null || Enum.IsDefined(query.Status.Value)) && query.SourceId != Guid.Empty && query.PayerId != Guid.Empty, 400, "INVALID_INVOICE_FILTER");
        var page = await store.ListAsync(query, scope, ct); return new(page.Items.Select(View).ToArray(), page.PageNumber, page.PageSize, page.Total);
    }
    public Task<InvoiceResultV1> ActAsync(Guid tenant, Guid id, InvoiceStatus target, InvoiceAction request, CancellationToken ct)
    {
        Require(request.Version is >= 0, 400, "INVOICE_VERSION_REQUIRED");
        return store.InInvoiceTransactionAsync(id, async () =>
        {
            var invoice = await store.ByIdAsync(id, tenant, ct) ?? throw new BillingException(404, "INVOICE_NOT_FOUND");
            if (target == InvoiceStatus.VOID) Payments.PaymentRules.Receiver(actor.Identity, invoice);
            else
            {
                actor.Association(tenant);
                Require(invoice.SourceType != InvoiceSourceType.PLATFORM_SUBSCRIPTION, 403, "PLATFORM_INVOICE_ADMINISTRATION_FORBIDDEN");
            }
            if (target == InvoiceStatus.ISSUED)
            {
                var lines = await store.LinesAsync(id, ct);
                Policy(() => { InvoiceRules.ValidateDraftForIssue(invoice, lines); return true; });
            }
            var changed = Policy(() => InvoiceRules.Transition(invoice, target, request.Version!.Value, clock.GetUtcNow(), ActorType.ACCOUNT, actor.Identity!.AccountId,
                target == InvoiceStatus.VOID
                    ? invoice.PayeeType == PayeeType.PLATFORM ? "Nền tảng hủy hóa đơn chưa thanh toán." : "Hiệp hội hủy hóa đơn chưa thanh toán."
                    : "Hiệp hội phát hành hóa đơn."));
            if (target == InvoiceStatus.VOID)
            {
                if (payments is null) throw new BillingException(503, "PAYMENT_CANCELLATION_UNAVAILABLE");
                await payments.CloseReceivableInvoiceAsync(invoice, ct);
            }
            store.AddHistory(changed); store.AddEvent(InvoiceEvents.Changed(invoice, changed));
            if (target == InvoiceStatus.ISSUED && invoice.SourceType == InvoiceSourceType.MEMBERSHIP_FEE) store.AddEvent(InvoiceEvents.Issued(invoice));
            await store.SaveAsync(ct);
            return View(invoice);
        }, ct);
    }
}

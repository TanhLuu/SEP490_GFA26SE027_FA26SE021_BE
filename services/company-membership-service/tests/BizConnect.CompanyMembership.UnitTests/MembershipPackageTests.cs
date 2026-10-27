using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

public sealed class MembershipPackageTests
{
    [Fact]
    public async Task ReconciliationActivatesPaidPurchaseWithoutBrokerAndLateDeliveryDoesNotExtendItAgain()
    {
        var f = new Fixture();
        var purchase = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default);
        var term = purchase.Purchase.Subscription;
        f.Billing.Status = "PAID";
        await f.Packages.ReconcileAsync(f.Member.CompanyId, f.Member.MembershipId, term.SubscriptionId, default);
        Assert.Equal(PackageSubscriptionStatus.PAID, term.Status); Assert.Equal(MembershipStatus.ACTIVE, f.Member.Status);
        Assert.Equal(f.Now.AddMonths(1), f.Member.EndsAt);
        Assert.Single(f.Data.OfType<MembershipHistory>(), x => x.EventType == "PACKAGE_PAID");
        await f.Packages.ReconcileAsync(f.Member.CompanyId, f.Member.MembershipId, term.SubscriptionId, default);
        Assert.True((await f.Pay(term, "PAID")).Processed);
        Assert.Equal(f.Now.AddMonths(1), f.Member.EndsAt);
        Assert.Single(f.Data.OfType<MembershipHistory>(), x => x.EventType == "PACKAGE_PAID");
    }
    [Theory]
    [InlineData(999)]
    [InlineData(1000.5)]
    [InlineData(50000001)]
    public async Task UnsupportedPayOsAmountDoesNotPersistAPendingPurchase(decimal price)
    {
        var f = new Fixture(); f.Offer.Price = price; f.Package.Price = price;
        var error = await Assert.ThrowsAsync<BusinessException>(() => f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default));
        Assert.Equal("PACKAGE_PAYMENT_AMOUNT_UNSUPPORTED", error.Code);
        Assert.Empty(f.Data.OfType<MembershipPackageSubscription>()); Assert.Equal(0, f.Billing.Creates);
    }

    [Fact]
    public async Task AssociationCancelsOnlyItsOwnMembersPendingPurchase()
    {
        var f = new Fixture();
        var result = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default);
        var term = result.Purchase.Subscription;
        Assert.Equal(403, (await Assert.ThrowsAsync<BusinessException>(() =>
            f.Packages.AssociationCancelAsync(Guid.NewGuid(), f.Member.MembershipId, term.SubscriptionId, default))).Status);
        f.Billing.Status = "PAID";
        Assert.Equal("PACKAGE_PAYMENT_ALREADY_COLLECTED", (await Assert.ThrowsAsync<BusinessException>(() =>
            f.Packages.AssociationCancelAsync(f.Member.TenantId, f.Member.MembershipId, term.SubscriptionId, default))).Code);
        f.Billing.Status = "ISSUED";
        var cancelled = await f.Packages.AssociationCancelAsync(f.Member.TenantId, f.Member.MembershipId, term.SubscriptionId, default);
        Assert.Equal(PackageSubscriptionStatus.VOID, cancelled.Subscription.Status);
        Assert.Equal(PackageVoidReasons.AssociationCancelled, Assert.Single(f.Data.OfType<MembershipHistory>()).Reason);
        Assert.Single(f.Data.OfType<OutboxMessage>(), x => x.EventType == MembershipNotifications.StatusChanged);
    }
    [Fact]
    public async Task PurchaseIsIdempotentAndOnePendingInvoiceUsesOfferPrice()
    {
        var f = new Fixture(); var request = f.Request();
        var result = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, request, default);
        var again = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, request, default);
        Assert.Equal(result.Purchase.Subscription.SubscriptionId, again.Purchase.Subscription.SubscriptionId);
        Assert.Equal(1, f.Billing.Creates); Assert.Equal(f.Offer.Price, f.Billing.Last!.Amount);
        Assert.Equal(f.Offer.PackageVersionId, f.Billing.Last.PackageVersionId);
        Assert.Equal(PackageSubscriptionStatus.PENDING, result.Purchase.Subscription.Status); Assert.Equal(MembershipStatus.PENDING_FEE, f.Member.Status);
        Assert.Equal("PENDING_PACKAGE_PURCHASE_EXISTS", (await Assert.ThrowsAsync<BusinessException>(() => f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default))).Code);
    }
    [Fact]
    public async Task DisabledOrForeignOfferCannotBePurchased()
    {
        var f = new Fixture(); f.Package.Status = ActiveStatus.INACTIVE;
        Assert.Equal("PACKAGE_OFFER_NOT_AVAILABLE", (await Assert.ThrowsAsync<BusinessException>(() => f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default))).Code);
        f.Package.Status = ActiveStatus.ACTIVE; f.Package.TenantId = Guid.NewGuid();
        Assert.Equal("PACKAGE_NOT_FOUND", (await Assert.ThrowsAsync<BusinessException>(() => f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default))).Code);
    }

    [Fact]
    public async Task RenewalHasSeparateInvoiceAndStartsAfterExistingTerm()
    {
        var f = new Fixture(); f.Member.Status = MembershipStatus.ACTIVE; f.Member.PackageId = f.Package.PackageId;
        var oldInvoice = Guid.NewGuid(); var oldEnd = f.Now.AddDays(10); f.Member.BillingInvoiceId = oldInvoice; f.Member.EndsAt = oldEnd;
        var result = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default);
        Assert.Equal(oldInvoice, f.Member.BillingInvoiceId); Assert.Equal(oldEnd, f.Member.EndsAt);
        Assert.NotEqual(oldInvoice, result.Purchase.Subscription.BillingInvoiceId);
        f.Billing.Status = "PAID"; await f.Pay(result.Purchase.Subscription, "PAID");
        Assert.Equal(oldEnd, result.Purchase.Subscription.StartsAt); Assert.Equal(oldEnd.AddMonths(1), f.Member.EndsAt);
    }
    [Fact]
    public async Task NonPaidOrWrongInvoiceCannotActivate()
    {
        var f = new Fixture(); var result = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default);
        Assert.True((await f.Pay(result.Purchase.Subscription, "ISSUED")).Processed);
        Assert.Equal(MembershipStatus.PENDING_FEE, f.Member.Status);
        f.Billing.Status = "PAID";
        var wrong = await f.Pay(result.Purchase.Subscription, "PAID", Guid.NewGuid());
        Assert.False(wrong.Processed); Assert.Equal("BILLING_EVENT_CORRELATION_MISMATCH", wrong.ErrorCode);
        Assert.Equal(MembershipStatus.PENDING_FEE, f.Member.Status);
    }

    [Fact]
    public async Task ActiveCompanyWithoutSaApprovedRegistrationCannotJoin()
    {
        var f = new Fixture(); f.Data.RemoveAll(x => x is BusinessRegistration);
        var service = new MembershipApplicationService(f.Store, new Actor(f.Member.CompanyId, f.Member.TenantId), new FixedClock(f.Now), new Tenant(), new UnusedDocuments());
        Assert.Equal("BUSINESS_REGISTRATION_NOT_APPROVED", (await Assert.ThrowsAsync<BusinessException>(() => service.CreateAsync(f.Member.CompanyId, new() { TenantId = f.Member.TenantId }, default))).Code);
    }
    [Fact]
    public async Task SaApprovedDossierAllowsJoiningWithoutAnotherDossier()
    {
        var f = new Fixture(); f.Data.Remove(f.Member);
        var app = new MembershipApplication { ApplicationId = Guid.NewGuid(), CompanyId = f.Member.CompanyId, TenantId = f.Member.TenantId, Status = MembershipApplicationStatus.SUBMITTED };
        f.Data.Add(app);
        var service = new MembershipApprovalService(f.Store, new Actor(f.Member.CompanyId, f.Member.TenantId), new FixedClock(f.Now), new(f.Store, new Quota()));
        var result = await service.ApproveAsync(app.TenantId, app.ApplicationId, new() { Version = app.Version }, default);
        Assert.Equal(MembershipStatus.PENDING_FEE, result.Membership.Status); Assert.Null(result.Membership.BillingInvoiceId);
        Assert.Equal(0, f.Billing.Creates);
    }

    [Theory]
    [InlineData(MembershipApplicationStatus.DRAFT)]
    [InlineData(MembershipApplicationStatus.SUBMITTED)]
    public async Task OpenJoinRequestPreventsAnotherDraftButAnotherAssociationIsIndependent(MembershipApplicationStatus status)
    {
        var f = new Fixture(); f.Data.Remove(f.Member);
        var service = new MembershipApplicationService(f.Store, new Actor(f.Member.CompanyId, f.Member.TenantId), new FixedClock(f.Now), new Tenant(), new UnusedDocuments());
        f.Data.Add(new MembershipApplication { ApplicationId = Guid.NewGuid(), CompanyId = f.Member.CompanyId, TenantId = f.Member.TenantId, Status = status });
        Assert.Equal("MEMBERSHIP_APPLICATION_ALREADY_EXISTS", (await Assert.ThrowsAsync<BusinessException>(() => service.CreateAsync(f.Member.CompanyId, new() { TenantId = f.Member.TenantId }, default))).Code);
        var different = await service.CreateAsync(f.Member.CompanyId, new() { TenantId = Guid.NewGuid() }, default);
        Assert.Equal(MembershipApplicationStatus.DRAFT, different.Application.Status);
    }
    [Theory]
    [InlineData(MembershipStatus.ACTIVE)]
    [InlineData(MembershipStatus.PENDING_FEE)]
    [InlineData(MembershipStatus.SUSPENDED)]
    [InlineData(MembershipStatus.EXPIRED)]
    public async Task ExistingMembershipPreventsNewApplication(MembershipStatus status)
    {
        var f = new Fixture(); f.Member.Status = status;
        var service = new MembershipApplicationService(f.Store, new Actor(f.Member.CompanyId, f.Member.TenantId), new FixedClock(f.Now), new Tenant(), new UnusedDocuments());
        Assert.Equal("MEMBERSHIP_ALREADY_EXISTS", (await Assert.ThrowsAsync<BusinessException>(() => service.CreateAsync(f.Member.CompanyId, new() { TenantId = f.Member.TenantId }, default))).Code);
    }
    private sealed class Fixture
    {
        public DateTimeOffset Now { get; }
        public readonly ICompanyStore Store = DispatchProxy.Create<ICompanyStore, TestStore>();
        public List<object> Data => ((TestStore)(object)Store).Rows;
        public Membership Member { get; } = new() { MembershipId = Guid.NewGuid(), TenantId = Guid.NewGuid(), CompanyId = Guid.NewGuid(), Status = MembershipStatus.PENDING_FEE };
        public MembershipPackage Package { get; }
        public MembershipPackageVersion Offer { get; }
        public FakeBilling Billing { get; } = new();
        public MembershipPackageService Packages { get; }
        public MembershipCatalogService Catalog { get; }
        public MembershipPromotionService Promotions { get; }
        private readonly BillingInvoiceStatusHandler _handler;
        public Fixture(DateTimeOffset? now = null)
        {
            Now = now ?? new DateTimeOffset(2026, 10, 13, 0, 0, 0, TimeSpan.Zero);
            Package = new() { PackageId = Guid.NewGuid(), TenantId = Member.TenantId, Status = ActiveStatus.ACTIVE, BillingCycle = "MONTHLY", Price = 10000, CurrentVersion = 1 };
            Offer = new() { PackageVersionId = Guid.NewGuid(), PackageId = Package.PackageId, Name = "Original", Description = "Original description", Price = 10000, BillingCycle = "MONTHLY", Version = 1, CreatedAt = Now };
            Package.CurrentVersionId = Offer.PackageVersionId;
            Data.AddRange([Member, Package, Offer, new Company { CompanyId = Member.CompanyId, Status = CompanyStatus.ACTIVE, VerifiedAt = Now.AddYears(-1) }]);
            Data.Add(new BusinessRegistration { RegistrationId = Guid.NewGuid(), CompanyId = Member.CompanyId, Status = BusinessRegistrationStatus.APPROVED, ReviewedAt = Now });
            var actor = new Actor(Member.CompanyId, Member.TenantId); var clock = Clock = new FixedClock(Now); var tenant = new Tenant();
            Promotions = new(Store, actor, clock);
            Packages = new(Store, actor, clock, Billing, new(Store, new Quota()), tenant, Promotions);
            Catalog = new(Store, actor, clock, tenant, Promotions); _handler = new(Store, clock, Billing);
            Lifecycle = new(Store, actor, clock, new(Store, new Quota()), _handler);
        }
        public MembershipLifecycleService Lifecycle { get; }
        public FixedClock Clock { get; }
        public MembershipLeaveService Leave() => new(Store, Lifecycle, Packages);
        public PackagePurchaseInput Request() => new() { PackageVersionId = Offer.PackageVersionId, ClientRequestId = Guid.NewGuid() };
        public Company Company => Data.OfType<Company>().Single();
        public CompanySuspensionService Suspension(IBusinessActor admin) => new(Store, admin, new FixedClock(Now), _handler);
        public Task<BillingEventResult> Pay(MembershipPackageSubscription term, string status, Guid? invoice = null)
        {
            var payload = new InvoiceStatusChangedV1(invoice ?? term.BillingInvoiceId!.Value, "MEMBERSHIP_FEE", term.SubscriptionId, Member.TenantId,
                "COMPANY", Member.CompanyId, "TENANT", Member.TenantId, "ISSUED", status, Now);
            return _handler.HandleVerifiedBillingAsync(new(Guid.NewGuid(), MembershipBillingRules.StatusChanged, 1, JsonSerializer.Serialize(payload, new JsonSerializerOptions(JsonSerializerDefaults.Web)), Now), default);
        }
    }
    public class TestStore : DispatchProxy
    {
        public List<object> Rows { get; } = [];
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            switch (method!.Name)
            {
                case "SerializedAsync": return ((Delegate)args![1]!).DynamicInvoke();
                case "TransactionAsync": return ((Delegate)args![0]!).DynamicInvoke();
                case "FindAsync": return GetType().GetMethod(nameof(Find))!.MakeGenericMethod(method.GetGenericArguments()).Invoke(this, [args![0]]);
                case "ListAsync": return GetType().GetMethod(nameof(List))!.MakeGenericMethod(method.GetGenericArguments()).Invoke(this, [args![0]]);
                case "LockMembershipAsync": return Task.FromResult(Rows.OfType<Membership>().SingleOrDefault(x => x.MembershipId == (Guid)args![0]! && x.TenantId == (Guid)args[1]!));
                case "LockInvitationAsync": return Task.FromResult(Rows.OfType<MembershipInvitation>().SingleOrDefault(x => x.InvitationId == (Guid)args![0]! && (args[2] is null || x.CompanyId == (Guid)args[2]!)));
                case "LockPackageSubscriptionAsync": return Task.FromResult(Rows.OfType<MembershipPackageSubscription>().SingleOrDefault(x => x.SubscriptionId == (Guid)args![0]!));
                case "Add": Rows.Add(args![0]!); return null;
                case "Remove": Rows.Remove(args![0]!); return null;
                case "CountAsync": return GetType().GetMethod(nameof(Count))!.MakeGenericMethod(method.GetGenericArguments()).Invoke(this, [args![0]]);
                case "Touch": ((IVersionedEntity)args![0]!).Version++; return null;
                case "SaveAsync": return Task.CompletedTask;
                default: throw new InvalidOperationException("Unexpected store call: " + method.Name);
            }
        }
        public Task<T?> Find<T>(Expression<Func<T, bool>> predicate) where T : class => Task.FromResult(Rows.OfType<T>().SingleOrDefault(predicate.Compile()));
        public Task<IReadOnlyList<T>> List<T>(Expression<Func<T, bool>> predicate) where T : class => Task.FromResult<IReadOnlyList<T>>(Rows.OfType<T>().Where(predicate.Compile()).ToArray());
        public Task<long> Count<T>(Expression<Func<T, bool>> predicate) where T : class => Task.FromResult((long)Rows.OfType<T>().Count(predicate.Compile()));
    }
    private sealed class Actor(Guid company, Guid tenant) : IBusinessActor
    {
        public Guid AccountId { get; } = Guid.NewGuid();
        public Task OwnerAsync(Guid id, CancellationToken ct) { Rules.Require(id == company, 403, "DENIED"); return Task.CompletedTask; }
        public Task AssociationAsync(Guid id, CancellationToken ct) { Rules.Require(id == tenant, 403, "DENIED"); return Task.CompletedTask; }
        public Task ApplicantAsync(CancellationToken ct) => Task.CompletedTask;
        public Task SuperAdminAsync(CancellationToken ct) => throw new InvalidOperationException();
    }
    private sealed class PlatformAdmin : IBusinessActor
    {
        public Guid AccountId { get; } = Guid.NewGuid();
        public Task SuperAdminAsync(CancellationToken ct) => Task.CompletedTask;
        public Task OwnerAsync(Guid id, CancellationToken ct) => throw new InvalidOperationException();
        public Task AssociationAsync(Guid id, CancellationToken ct) => throw new InvalidOperationException();
        public Task ApplicantAsync(CancellationToken ct) => throw new InvalidOperationException();
    }
    private sealed class FixedClock(DateTimeOffset now) : TimeProvider { public DateTimeOffset Now = now; public override DateTimeOffset GetUtcNow() => Now; }
    private sealed class Tenant : ITargetTenantValidation { public Task<TargetTenantState> ValidateAsync(Guid id, CancellationToken ct) => Task.FromResult(TargetTenantState.ACTIVE); }
    private sealed class UnusedDocuments : IDocumentStorage
    {
        public Task<StoredDocument> PutAsync(string kind, Guid id, Stream content, string contentType, CancellationToken ct) => throw new InvalidOperationException();
        public Task<DocumentDownload> ReadAsync(string kind, Guid id, string key, string checksum, string fileName, CancellationToken ct) => throw new InvalidOperationException();
        public Task DeleteAsync(string kind, Guid id, string key, CancellationToken ct) => throw new InvalidOperationException();
    }
    private sealed class ApprovedDocumentStorage(Guid registration, BusinessRegistrationDocument document) : IDocumentStorage
    {
        public int Reads { get; private set; }
        public Task<DocumentDownload> ReadAsync(string kind, Guid id, string key, string checksum, string fileName, CancellationToken ct)
        {
            Assert.Equal("registration", kind); Assert.Equal(registration, id);
            Assert.Equal(document.ObjectKey, key); Assert.Equal(document.ChecksumSha256, checksum); Reads++;
            return Task.FromResult(new DocumentDownload([37, 80, 68, 70], "application/pdf", document.FileName));
        }
        public Task<StoredDocument> PutAsync(string kind, Guid id, Stream content, string contentType, CancellationToken ct) => throw new InvalidOperationException("Join request must not upload another dossier.");
        public Task DeleteAsync(string kind, Guid id, string key, CancellationToken ct) => throw new InvalidOperationException("Join request must not delete the SA-approved dossier.");
    }
    private sealed class Quota : IPlatformMembershipQuota { public Task<decimal?> LimitAsync(Guid id, CancellationToken ct) => Task.FromResult<decimal?>(null); }
    private sealed class FakeBilling : IBillingMembershipFeeClient
    {
        public Task CancelAsync(Guid tenantId, Guid obligationId, Guid companyId, string reason, CancellationToken ct)
        {
            Rules.Require(Status != "PAID", 409, "PACKAGE_PAYMENT_ALREADY_COLLECTED");
            Rules.Require(_invoices.TryGetValue(obligationId, out var invoice) && invoice.TenantId == tenantId && invoice.PayerId == companyId, 409, "BILLING_CORRELATION_CONFLICT");
            Status = "VOID"; return Task.CompletedTask;
        }
        private readonly Dictionary<Guid, BillingInvoiceReference> _invoices = [];
        public int Creates; public MembershipFeeInvoiceRequestV1? Last; public string Status = "ISSUED"; public bool Unavailable, RejectCreate;
        public Task<BillingInvoiceReference?> FindBySourceAsync(Guid tenantId, Guid obligationId, CancellationToken ct)
        {
            if (Unavailable) throw new BusinessException(503, "BILLING_UNAVAILABLE");
            return Task.FromResult(_invoices.TryGetValue(obligationId, out var invoice) ? invoice with { Status = Status } : null);
        }
        public Task<BillingInvoiceReference> CreateAsync(MembershipFeeInvoiceRequestV1 request, CancellationToken ct)
        {
            if (Unavailable) throw new BusinessException(503, "BILLING_UNAVAILABLE");
            if (RejectCreate) throw new BusinessException(400, "BILLING_REQUEST_REJECTED");
            Creates++; Last = request;
            var invoice = new BillingInvoiceReference(Guid.NewGuid(), request.TenantId, "MEMBERSHIP_FEE", request.MembershipFeeObligationId, "COMPANY", request.CompanyId, "TENANT", request.TenantId, request.DueAt, Status);
            _invoices[request.MembershipFeeObligationId] = invoice; return Task.FromResult(invoice);
        }
    }
}

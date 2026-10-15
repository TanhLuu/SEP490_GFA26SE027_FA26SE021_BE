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
    [Theory]
    [InlineData(2026, 1, 31, "MONTHLY", 2026, 2, 28)]
    [InlineData(2028, 2, 29, "YEARLY", 2029, 2, 28)]
    public void CalendarTermsHandleMonthEnds(int year, int month, int day, string cycle, int ey, int em, int ed)
        => Assert.Equal(new DateTimeOffset(ey, em, ed, 0, 0, 0, TimeSpan.Zero), PackageTermRules.End(new(year, month, day, 0, 0, 0, TimeSpan.Zero), cycle));

    [Fact]
    public async Task CatalogEditPublishesImmutableOfferAndCycleCannotChange()
    {
        var f = new Fixture();
        var first = await f.Catalog.WritePackageAsync(f.Member.TenantId, null, Input(100), default);
        var version = f.Data.OfType<MembershipPackageVersion>().Single(x => x.PackageVersionId == first.CurrentVersionId);
        await f.Catalog.WritePackageAsync(f.Member.TenantId, first.PackageId, Input(200), default);
        Assert.Equal(100, version.Price); Assert.Equal(2, first.CurrentVersion); Assert.Equal(200, first.Price);
        var error = await Assert.ThrowsAsync<BusinessException>(() => f.Catalog.WritePackageAsync(f.Member.TenantId, first.PackageId, Input(200, "YEARLY"), default));
        Assert.Equal("PACKAGE_CYCLE_IMMUTABLE", error.Code);
        Assert.Equal(2, first.CurrentVersion);
    }
    [Fact]
    public async Task BenefitNoLongerOfferedKeepsItsPackageConfigurationAndCannotBeChanged()
    {
        var f = new Fixture();
        var definition = new MembershipBenefitDefinition { Code = "FROZEN", Name = "Frozen", Unit = "x", EnforcedBy = "test-service",
            MeasureKind = BenefitMeasureKind.COUNTER, ResetPeriod = BenefitResetPeriod.MONTH,
            DefaultWhenUnset = BenefitDefaultWhenUnset.UNLIMITED, Status = ActiveStatus.ACTIVE };
        f.Data.Add(definition);
        var package = await f.Catalog.WritePackageAsync(f.Member.TenantId, null, Limited(100, new("FROZEN", true, 5)), default);
        definition.Status = ActiveStatus.INACTIVE;
        Assert.Equal("PACKAGE_BENEFIT_NOT_OFFERED", (await Assert.ThrowsAsync<BusinessException>(() => f.Catalog.WritePackageAsync(
            f.Member.TenantId, package.PackageId, Limited(100, new("FROZEN", true, 50)), default))).Code);
        await f.Catalog.WritePackageAsync(f.Member.TenantId, package.PackageId, Limited(200, new("FROZEN", true, 5)), default);
        await f.Catalog.WritePackageAsync(f.Member.TenantId, package.PackageId, Input(300), default);
        var kept = f.Data.OfType<MembershipPackageVersionBenefit>().Single(x => x.PackageVersionId == package.CurrentVersionId && x.BenefitCode == "FROZEN");
        Assert.Equal((true, 5L), (kept.Included, kept.LimitValue));
    }
    [Theory]
    [InlineData(0, "MONTHLY", "INVALID_PACKAGE_PRICE")]
    [InlineData(-1, "MONTHLY", "INVALID_PACKAGE_PRICE")]
    [InlineData(100, "ONE_TIME", "INVALID_PACKAGE_CYCLE")]
    public async Task InvalidOffersCannotBeSaved(decimal price, string cycle, string code)
    {
        var f = new Fixture();
        Assert.Equal(code, (await Assert.ThrowsAsync<BusinessException>(() => f.Catalog.WritePackageAsync(f.Member.TenantId, null, Input(price, cycle), default))).Code);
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
        Assert.Equal("PENDING", result.Purchase.Subscription.Status); Assert.Equal(MembershipStatus.PENDING_FEE, f.Member.Status);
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
    public async Task OwnerIsolationAndExistingLegacyInvoiceArePreserved()
    {
        var f = new Fixture();
        Assert.Equal(403, (await Assert.ThrowsAsync<BusinessException>(() => f.Packages.HistoryAsync(Guid.NewGuid(), f.Member.MembershipId, default))).Status);
        f.Member.BillingInvoiceId = Guid.NewGuid();
        Assert.Equal("EXISTING_MEMBERSHIP_INVOICE_REQUIRES_PAYMENT", (await Assert.ThrowsAsync<BusinessException>(() => f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default))).Code);
    }
    [Fact]
    public async Task FailedProvisioningRetainsPendingPurchaseForRetry()
    {
        var f = new Fixture(); f.Billing.Unavailable = true;
        var request = f.Request();
        var result = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, request, default);
        Assert.Equal("BILLING_UNAVAILABLE", result.InvoiceProvisioningStatus);
        Assert.Null(result.Purchase.Subscription.BillingInvoiceId); Assert.Single(f.Data.OfType<MembershipPackageSubscription>());
        f.Billing.Unavailable = false;
        var retry = await f.Packages.RetryAsync(f.Member.CompanyId, f.Member.MembershipId, result.Purchase.Subscription.SubscriptionId, default);
        Assert.Equal("PROVISIONED", retry.InvoiceProvisioningStatus); Assert.Single(f.Data.OfType<MembershipPackageSubscription>());
    }
    [Fact]
    public async Task PaidTermSurvivesCatalogChangesAndDuplicateDeliveryDoesNotExtend()
    {
        var f = new Fixture();
        var result = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default);
        f.Package.Status = ActiveStatus.INACTIVE; f.Billing.Status = "PAID";
        Assert.True((await f.Pay(result.Purchase.Subscription, "PAID")).Processed);
        Assert.Equal(MembershipStatus.ACTIVE, f.Member.Status); var end = f.Member.EndsAt;
        Assert.Equal(f.Now.AddMonths(1), end);
        Assert.True((await f.Pay(result.Purchase.Subscription, "PAID")).Processed);
        Assert.Equal(end, f.Member.EndsAt); Assert.Single(f.Data.OfType<MembershipHistory>());
        await f.Catalog.WritePackageAsync(f.Member.TenantId, f.Package.PackageId, Input(999), default);
        var history = await f.Packages.HistoryAsync(f.Member.CompanyId, f.Member.MembershipId, default);
        Assert.Equal(100, history.Single().PackageVersion.Price); Assert.Equal("Original benefits", history.Single().PackageVersion.Benefits);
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
    public async Task PaidApplicationSourceWithoutPackageSubscriptionCannotActivate()
    {
        var f = new Fixture(); var application = Guid.NewGuid(); var invoice = Guid.NewGuid();
        f.Member.SourceId = application; f.Member.BillingInvoiceId = invoice;
        f.Data.Add(new MembershipApplication { ApplicationId = application, TenantId = f.Member.TenantId,
            CompanyId = f.Member.CompanyId, Status = MembershipApplicationStatus.APPROVED });
        f.Billing.Status = "PAID";
        var result = await f.Pay(new MembershipPackageSubscription { SubscriptionId = application,
            MembershipId = f.Member.MembershipId, BillingInvoiceId = invoice }, "PAID");
        Assert.False(result.Processed); Assert.Equal("BILLING_EVENT_CORRELATION_MISMATCH", result.ErrorCode);
        Assert.Equal(MembershipStatus.PENDING_FEE, f.Member.Status); Assert.Null(f.Member.EndsAt);
        Assert.Empty(f.Data.OfType<MembershipHistory>());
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
    private static PackageInput Input(decimal price, string cycle = "MONTHLY") => new() { Code = "PACKAGE", Name = "Member package", Price = price, BillingCycle = cycle, Benefits = "Changed benefits" };
    private static PackageInput Limited(decimal price, PackageBenefitInput benefit) => new() { Code = "PACKAGE", Name = "Member package", Price = price, BillingCycle = "MONTHLY", Benefits = "Changed benefits", BenefitLimits = [benefit] };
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
    [Fact]
    public async Task ApprovedBusinessDocumentViewHasNoStorageKeysAndTenantCannotReadDraftOrOtherDocument()
    {
        var f = new Fixture(); var registration = f.Data.OfType<BusinessRegistration>().Single();
        var app = new MembershipApplication { ApplicationId = Guid.NewGuid(), CompanyId = f.Member.CompanyId, TenantId = f.Member.TenantId, Status = MembershipApplicationStatus.SUBMITTED };
        f.Data.Add(app);
        f.Data.Add(new BusinessRegistrationDocument { DocumentId = Guid.NewGuid(), RegistrationId = registration.RegistrationId, DocumentType = "BUSINESS_REGISTRATION_CERTIFICATE", FileName = "certificate.pdf", ObjectKey = "private-storage-key", ChecksumSha256 = "private-checksum" });
        var service = new MembershipApplicationService(f.Store, new Actor(f.Member.CompanyId, f.Member.TenantId), new FixedClock(f.Now), new Tenant(), new UnusedDocuments());
        var view = await service.ReviewAsync(app.TenantId, app.ApplicationId, default);
        Assert.Single(view.ApprovedBusinessRegistration!.Documents);
        Assert.DoesNotContain("private-", JsonSerializer.Serialize(view.ApprovedBusinessRegistration));
        Assert.Equal(403, (await Assert.ThrowsAsync<BusinessException>(() => service.ReviewAsync(Guid.NewGuid(), app.ApplicationId, default))).Status);
        Assert.Equal(404, (await Assert.ThrowsAsync<BusinessException>(() => service.DownloadApprovedBusinessAsync(app.ApplicationId, Guid.NewGuid(), app.TenantId, default))).Status);
        app.Status = MembershipApplicationStatus.DRAFT;
        Assert.Null((await service.ReviewAsync(app.TenantId, app.ApplicationId, default)).ApprovedBusinessRegistration);
        Assert.Equal(403, (await Assert.ThrowsAsync<BusinessException>(() => service.DownloadApprovedBusinessAsync(app.ApplicationId, f.Data.OfType<BusinessRegistrationDocument>().Single().DocumentId, app.TenantId, default))).Status);
    }
    [Fact]
    public async Task JoiningDownloadReadsTheApprovedRegistrationFileWithoutCopyingAnotherDossier()
    {
        var f = new Fixture(); var registration = f.Data.OfType<BusinessRegistration>().Single();
        var document = new BusinessRegistrationDocument { DocumentId = Guid.NewGuid(), RegistrationId = registration.RegistrationId,
            DocumentType = "BUSINESS_REGISTRATION_CERTIFICATE", FileName = "certificate.pdf", ObjectKey = "approved-original", ChecksumSha256 = "verified-original" };
        var app = new MembershipApplication { ApplicationId = Guid.NewGuid(), CompanyId = f.Member.CompanyId, TenantId = f.Member.TenantId, Status = MembershipApplicationStatus.SUBMITTED };
        f.Data.AddRange([document, app]);
        var storage = new ApprovedDocumentStorage(registration.RegistrationId, document);
        var service = new MembershipApplicationService(f.Store, new Actor(f.Member.CompanyId, f.Member.TenantId), new FixedClock(f.Now), new Tenant(), storage);
        var ownerDownload = await service.DownloadApprovedBusinessAsync(app.ApplicationId, document.DocumentId, null, default);
        var associationDownload = await service.DownloadApprovedBusinessAsync(app.ApplicationId, document.DocumentId, app.TenantId, default);
        Assert.Equal(ownerDownload.Bytes, associationDownload.Bytes); Assert.Equal("certificate.pdf", associationDownload.FileName);
        Assert.Equal(2, storage.Reads);
    }
    [Fact]
    public async Task EligibilityApprovalDoesNotSelectPackageOrCallBilling()
    {
        var f = new Fixture(); f.Data.Remove(f.Member); f.Package.Status = ActiveStatus.INACTIVE; f.Billing.Unavailable = true;
        var app = new MembershipApplication { ApplicationId = Guid.NewGuid(), CompanyId = f.Member.CompanyId, TenantId = f.Member.TenantId, Status = MembershipApplicationStatus.SUBMITTED };
        f.Data.Add(app);
        var service = new MembershipApprovalService(f.Store, new Actor(f.Member.CompanyId, f.Member.TenantId), new FixedClock(f.Now), new(f.Store, new Quota()));
        var result = await service.ApproveAsync(app.TenantId, app.ApplicationId, new() { Version = app.Version }, default);
        Assert.Equal("AWAITING_PACKAGE_SELECTION", result.InvoiceProvisioningStatus);
        Assert.Null(result.Membership.PackageId); Assert.Null(result.Membership.BillingInvoiceId); Assert.Null(result.Membership.EndsAt);
        Assert.Equal(MembershipStatus.PENDING_FEE, result.Membership.Status);
        Assert.Equal(0, f.Billing.Creates); Assert.Empty(f.Data.OfType<MembershipPackageSubscription>());
    }
    [Fact]
    public async Task DraftCanSubmitEvenWhenPackageCatalogIsInactive()
    {
        var f = new Fixture(); f.Package.Status = ActiveStatus.INACTIVE;
        var app = new MembershipApplication { ApplicationId = Guid.NewGuid(), CompanyId = f.Member.CompanyId, TenantId = f.Member.TenantId, Status = MembershipApplicationStatus.DRAFT };
        f.Data.Add(app);
        var service = new MembershipApplicationService(f.Store, new Actor(f.Member.CompanyId, f.Member.TenantId), new FixedClock(f.Now), new Tenant(), new UnusedDocuments());
        var result = await service.SubmitAsync(app.ApplicationId, new() { Version = app.Version }, default);
        Assert.Equal(MembershipApplicationStatus.SUBMITTED, result.Application.Status);
        Assert.Empty(f.Data.OfType<MembershipPackageSubscription>()); Assert.Equal(0, f.Billing.Creates);
    }
    [Fact]
    public async Task AnotherPackageCannotReplaceAnUnexpiredPaidTerm()
    {
        var f = new Fixture(); f.Member.Status = MembershipStatus.ACTIVE; f.Member.PackageId = Guid.NewGuid(); f.Member.EndsAt = f.Now.AddDays(10);
        Assert.Equal("PACKAGE_CHANGE_REQUIRES_TERM_END", (await Assert.ThrowsAsync<BusinessException>(() => f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default))).Code);
        Assert.Empty(f.Data.OfType<MembershipPackageSubscription>()); Assert.Equal(0, f.Billing.Creates);
    }
    [Fact]
    public async Task InvoiceDueDateUsesPersistedPostgresPrecision()
    {
        var f = new Fixture(new DateTimeOffset(2026, 10, 13, 0, 0, 0, TimeSpan.Zero).AddTicks(17));
        var result = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default);
        Assert.Equal(0, result.Purchase.Subscription.DueAt.UtcTicks % TimeSpan.TicksPerMicrosecond);
        Assert.Equal(result.Purchase.Subscription.DueAt, f.Billing.Last!.DueAt);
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
        private readonly BillingInvoiceStatusHandler _handler;
        public Fixture(DateTimeOffset? now = null)
        {
            Now = now ?? new DateTimeOffset(2026, 10, 13, 0, 0, 0, TimeSpan.Zero);
            Package = new() { PackageId = Guid.NewGuid(), TenantId = Member.TenantId, Status = ActiveStatus.ACTIVE, BillingCycle = "MONTHLY", Price = 100, CurrentVersion = 1 };
            Offer = new() { PackageVersionId = Guid.NewGuid(), PackageId = Package.PackageId, Name = "Original", Benefits = "Original benefits", Price = 100, BillingCycle = "MONTHLY", Version = 1, CreatedAt = Now };
            Package.CurrentVersionId = Offer.PackageVersionId;
            Data.AddRange([Member, Package, Offer, new Company { CompanyId = Member.CompanyId, Status = CompanyStatus.ACTIVE }]);
            Data.Add(new BusinessRegistration { RegistrationId = Guid.NewGuid(), CompanyId = Member.CompanyId, Status = BusinessRegistrationStatus.APPROVED, ReviewedAt = Now });
            var actor = new Actor(Member.CompanyId, Member.TenantId); var clock = new FixedClock(Now); var tenant = new Tenant();
            Packages = new(Store, actor, clock, Billing, new(Store, new Quota()), tenant);
            Catalog = new(Store, actor, clock, tenant); _handler = new(Store, clock, Billing);
        }
        public PackagePurchaseInput Request() => new() { PackageVersionId = Offer.PackageVersionId, ClientRequestId = Guid.NewGuid() };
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
                case "LockPackageSubscriptionAsync": return Task.FromResult(Rows.OfType<MembershipPackageSubscription>().SingleOrDefault(x => x.SubscriptionId == (Guid)args![0]!));
                case "Add": Rows.Add(args![0]!); return null;
                case "Touch": ((IVersionedEntity)args![0]!).Version++; return null;
                case "SaveAsync": return Task.CompletedTask;
                default: throw new InvalidOperationException("Unexpected store call: " + method.Name);
            }
        }
        public Task<T?> Find<T>(Expression<Func<T, bool>> predicate) where T : class => Task.FromResult(Rows.OfType<T>().SingleOrDefault(predicate.Compile()));
        public Task<IReadOnlyList<T>> List<T>(Expression<Func<T, bool>> predicate) where T : class => Task.FromResult<IReadOnlyList<T>>(Rows.OfType<T>().Where(predicate.Compile()).ToArray());
    }
    private sealed class Actor(Guid company, Guid tenant) : IBusinessActor
    {
        public Guid AccountId { get; } = Guid.NewGuid();
        public Task OwnerAsync(Guid id, CancellationToken ct) { Rules.Require(id == company, 403, "DENIED"); return Task.CompletedTask; }
        public Task AssociationAsync(Guid id, CancellationToken ct) { Rules.Require(id == tenant, 403, "DENIED"); return Task.CompletedTask; }
        public Task ApplicantAsync(CancellationToken ct) => Task.CompletedTask;
        public Task SuperAdminAsync(CancellationToken ct) => throw new InvalidOperationException();
    }
    private sealed class FixedClock(DateTimeOffset now) : TimeProvider { public override DateTimeOffset GetUtcNow() => now; }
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
        private readonly Dictionary<Guid, BillingInvoiceReference> _invoices = [];
        public int Creates; public MembershipFeeInvoiceRequestV1? Last; public string Status = "ISSUED"; public bool Unavailable;
        public Task<BillingInvoiceReference?> FindBySourceAsync(Guid tenantId, Guid obligationId, CancellationToken ct)
        {
            if (Unavailable) throw new BusinessException(503, "BILLING_UNAVAILABLE");
            return Task.FromResult(_invoices.TryGetValue(obligationId, out var invoice) ? invoice with { Status = Status } : null);
        }
        public Task<BillingInvoiceReference> CreateAsync(MembershipFeeInvoiceRequestV1 request, CancellationToken ct)
        {
            Creates++; Last = request;
            var invoice = new BillingInvoiceReference(Guid.NewGuid(), request.TenantId, "MEMBERSHIP_FEE", request.MembershipFeeObligationId, "COMPANY", request.CompanyId, "TENANT", request.TenantId, request.DueAt, Status);
            _invoices[request.MembershipFeeObligationId] = invoice; return Task.FromResult(invoice);
        }
    }
}

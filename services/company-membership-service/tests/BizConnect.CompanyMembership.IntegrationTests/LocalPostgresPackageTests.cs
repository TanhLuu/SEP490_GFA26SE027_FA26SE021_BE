using System.Buffers.Binary;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Business;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests;

public sealed class LocalPostgresFactAttribute : FactAttribute
{
    public LocalPostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIZCONNECT_LOCAL_PACKAGE_TEST_CONNECTION")))
            Skip = "Opt in with BIZCONNECT_LOCAL_PACKAGE_TEST_CONNECTION to use the existing LOCAL database with rollback.";
    }
}

// Opt-in component integration tests. No PostgreSQL collection/containers, DDL,
// migration or committed writes. Persistence is real; Billing/identity are test ports.
public sealed class LocalPostgresPackageTests
{
    [LocalPostgresFact]
    public async Task ApprovalPurchasePaymentAndRenewalPersistCorrectTerms()
    {
        await using var f = await Scenario.OpenAsync();
        var member = await f.ApproveAsync();
        Assert.Null(member.PackageId); Assert.Null(member.BillingInvoiceId);
        Assert.Equal(MembershipStatus.PENDING_FEE, member.Status); Assert.Equal(0, f.Billing.Creates);
        var offer = await f.Catalog.WritePackageAsync(f.Tenant, null, Input(120000), default);
        var bought = await f.Packages.PurchaseAsync(f.Company, member.MembershipId, Request(offer), default);
        Assert.Equal("PROVISIONED", bought.InvoiceProvisioningStatus);
        Assert.Equal(120000m, f.Billing.Last!.Amount); Assert.Equal(offer.CurrentVersionId, f.Billing.Last.PackageVersionId);
        Assert.Equal(MembershipStatus.PENDING_FEE, (await f.ReloadAsync(member)).Status);
        f.Billing.Status = "PAID";
        Assert.True((await f.EventAsync(bought, "PAID")).Processed);
        member = await f.ReloadAsync(member);
        var end = member.EndsAt;
        Assert.Equal(MembershipStatus.ACTIVE, member.Status); Assert.Equal(f.Clock.GetUtcNow().AddMonths(1), end);
        Assert.True((await f.EventAsync(bought, "PAID")).Processed);
        Assert.Equal(end, (await f.ReloadAsync(member)).EndsAt);
        var oldInvoice = member.BillingInvoiceId;
        var renewal = await f.Packages.PurchaseAsync(f.Company, member.MembershipId, Request(offer), default);
        Assert.NotEqual(oldInvoice, renewal.Purchase.Subscription.BillingInvoiceId);
        Assert.Equal(oldInvoice, (await f.ReloadAsync(member)).BillingInvoiceId);
        Assert.True((await f.EventAsync(renewal, "PAID")).Processed);
        Assert.Equal(end, renewal.Purchase.Subscription.StartsAt);
        Assert.Equal(end!.Value.AddMonths(1), (await f.ReloadAsync(member)).EndsAt);
        Assert.Equal(2, await f.Db.MembershipPackageSubscriptions.CountAsync(x => x.MembershipId == member.MembershipId));
    }

    [LocalPostgresFact]
    public async Task BillingFailureRetryAndRepeatedRequestKeepOnePurchase()
    {
        await using var f = await Scenario.OpenAsync();
        var member = await f.ApproveAsync();
        var offer = await f.Catalog.WritePackageAsync(f.Tenant, null, Input(120000), default);
        var request = Request(offer); f.Billing.Unavailable = true;
        var first = await f.Packages.PurchaseAsync(f.Company, member.MembershipId, request, default);
        Assert.Equal("BILLING_UNAVAILABLE", first.InvoiceProvisioningStatus);
        Assert.Null(first.Purchase.Subscription.BillingInvoiceId);
        f.Billing.Unavailable = false;
        var retried = await f.Packages.RetryAsync(f.Company, member.MembershipId, first.Purchase.Subscription.SubscriptionId, default);
        var repeated = await f.Packages.PurchaseAsync(f.Company, member.MembershipId, request, default);
        Assert.Equal(retried.Purchase.Subscription.SubscriptionId, repeated.Purchase.Subscription.SubscriptionId);
        Assert.Equal(1, f.Billing.Creates);
        Assert.Single(await f.Db.MembershipPackageSubscriptions.Where(x => x.MembershipId == member.MembershipId).ToListAsync());
        Assert.Equal("PENDING_PACKAGE_PURCHASE_EXISTS", (await Assert.ThrowsAsync<BusinessException>(() => f.Packages.PurchaseAsync(f.Company, member.MembershipId, Request(offer), default))).Code);
        Assert.Equal(MembershipStatus.PENDING_FEE, (await f.ReloadAsync(member)).Status);
    }

    [LocalPostgresFact]
    public async Task VersionsPreservePurchasedPriceAndDeactivationDoesNotCancelPaidTerm()
    {
        await using var f = await Scenario.OpenAsync();
        var member = await f.ApproveAsync();
        var offer = await f.Catalog.WritePackageAsync(f.Tenant, null, Input(120000), default);
        var firstVersion = offer.CurrentVersionId;
        var bought = await f.Packages.PurchaseAsync(f.Company, member.MembershipId, Request(offer), default);
        await f.Catalog.WritePackageAsync(f.Tenant, offer.PackageId, Input(240000), default);
        await f.Catalog.SetPackageActiveAsync(f.Tenant, offer.PackageId, false, default);
        f.Billing.Status = "PAID";
        Assert.True((await f.EventAsync(bought, "PAID")).Processed);
        Assert.Equal(MembershipStatus.ACTIVE, (await f.ReloadAsync(member)).Status);
        var history = Assert.Single(await f.Packages.HistoryAsync(f.Company, member.MembershipId, default));
        Assert.Equal(firstVersion, history.PackageVersion.PackageVersionId); Assert.Equal(120000m, history.PackageVersion.Price);
        Assert.Equal("Original description", history.PackageVersion.Description);
        Assert.Equal(2, await f.Db.MembershipPackageVersions.CountAsync(x => x.PackageId == offer.PackageId));
        Assert.Equal("PACKAGE_CYCLE_IMMUTABLE", (await Assert.ThrowsAsync<BusinessException>(() => f.Catalog.WritePackageAsync(f.Tenant, offer.PackageId, Input(240000, "YEARLY"), default))).Code);
        var disabled = await f.Db.MembershipPackages.SingleAsync(x => x.PackageId == offer.PackageId);
        Assert.Equal("PACKAGE_OFFER_NOT_AVAILABLE", (await Assert.ThrowsAsync<BusinessException>(() => f.Packages.PurchaseAsync(f.Company, member.MembershipId, Request(disabled), default))).Code);
    }

    [LocalPostgresFact]
    public async Task InvalidOrUnpaidBillingEventsCannotActivate()
    {
        await using var f = await Scenario.OpenAsync();
        var member = await f.ApproveAsync();
        var offer = await f.Catalog.WritePackageAsync(f.Tenant, null, Input(120000), default);
        var bought = await f.Packages.PurchaseAsync(f.Company, member.MembershipId, Request(offer), default);
        Assert.True((await f.EventAsync(bought, "ISSUED")).Processed);
        Assert.False((await f.EventAsync(bought, "PAID", Guid.NewGuid())).Processed);
        Assert.False((await f.EventAsync(bought, "PAID", occurred: f.Clock.GetUtcNow().AddDays(-1))).Processed);
        Assert.False((await f.EventAsync(bought, "PAID")).Processed); // Billing still ISSUED.
        Assert.Equal(MembershipStatus.PENDING_FEE, (await f.ReloadAsync(member)).Status);
        Assert.Null(member.EndsAt);
        Assert.Equal(4, await f.Db.InboxMessages.CountAsync(x => f.Deliveries.Contains(x.EventId)));
    }

    [LocalPostgresFact]
    public async Task OwnershipTenantAndPaidPackageIsolationRemainEnforced()
    {
        await using var f = await Scenario.OpenAsync();
        var member = await f.ApproveAsync();
        var offer = await f.Catalog.WritePackageAsync(f.Tenant, null, Input(120000), default);
        Assert.Equal(403, (await Assert.ThrowsAsync<BusinessException>(() => f.Packages.PurchaseAsync(Guid.NewGuid(), member.MembershipId, Request(offer), default))).Status);
        var foreign = new MembershipPackage { PackageId = Guid.NewGuid(), TenantId = Guid.NewGuid(), Code = "FOREIGN", Name = "Foreign", Status = ActiveStatus.ACTIVE, CreatedAt = f.Clock.GetUtcNow(), UpdatedAt = f.Clock.GetUtcNow() };
        var foreignVersion = new MembershipPackageVersion { PackageVersionId = Guid.NewGuid(), PackageId = foreign.PackageId, Version = 1, Name = "Foreign", Price = 120000, BillingCycle = "MONTHLY", CreatedAt = f.Clock.GetUtcNow() };
        foreign.CurrentVersionId = foreignVersion.PackageVersionId; f.Db.AddRange(foreign, foreignVersion); await f.Db.SaveChangesAsync();
        Assert.Equal("PACKAGE_NOT_FOUND", (await Assert.ThrowsAsync<BusinessException>(() => f.Packages.PurchaseAsync(f.Company, member.MembershipId, Request(foreign), default))).Code);
        var bought = await f.Packages.PurchaseAsync(f.Company, member.MembershipId, Request(offer), default);
        f.Billing.Status = "PAID"; await f.EventAsync(bought, "PAID");
        var other = await f.Catalog.WritePackageAsync(f.Tenant, null, Input(240000), default);
        var before=await f.ReloadAsync(member);var oldPackage=before.PackageId;var oldEnd=before.EndsAt;
        var queued=await f.Packages.PurchaseAsync(f.Company,member.MembershipId,Request(other),default);
        Assert.Equal(PackageSubscriptionStatus.PENDING,queued.Purchase.Subscription.Status);
        var unchanged=await f.ReloadAsync(member);Assert.Equal(oldPackage,unchanged.PackageId);Assert.Equal(oldEnd,unchanged.EndsAt);
        Assert.Equal("PENDING_PACKAGE_PURCHASE_EXISTS",(await Assert.ThrowsAsync<BusinessException>(()=>f.Packages.PurchaseAsync(f.Company,member.MembershipId,Request(offer),default))).Code);
        Assert.Equal(2,await f.Db.MembershipPackageSubscriptions.CountAsync(x=>x.MembershipId==member.MembershipId));
    }

    private static PackageInput Input(decimal price, string cycle = "MONTHLY") => new() { Code = "ROLLBACK_" + Guid.NewGuid().ToString("N"), Name = "Rollback package", Price = price, BillingCycle = cycle, Description = "Original description" };
    private static PackagePurchaseInput Request(MembershipPackage package) => new() { PackageVersionId = package.CurrentVersionId!.Value, ClientRequestId = Guid.NewGuid() };

    private sealed class Scenario : IAsyncDisposable
    {
        public CompanyMembershipDbContext Db { get; }
        private readonly IDbContextTransaction transaction;
        private readonly string connection;
        public Guid Tenant { get; } = Guid.NewGuid();
        public Guid Company { get; } = Guid.NewGuid();
        private Guid Application { get; } = Guid.NewGuid();
        public Clock Clock { get; } = new();
        public Billing Billing { get; } = new();
        public List<Guid> Deliveries { get; } = [];
        public MembershipCatalogService Catalog { get; }
        public MembershipPackageService Packages { get; }
        private readonly MembershipApprovalService approval;
        private readonly BillingInvoiceStatusHandler events;
        private Scenario(string connection, CompanyMembershipDbContext db, IDbContextTransaction transaction)
        {
            this.connection = connection; Db = db; this.transaction = transaction;
            var store = DispatchProxy.Create<ICompanyStore, RollbackStore>();
            ((RollbackStore)(object)store).Initialize(db, transaction);
            var actor = new Actor(Company, Tenant); var quota = new MembershipQuotaGuard(store, new UnlimitedQuota());
            var promotions = new MembershipPromotionService(store, actor, Clock);
            Catalog = new(store, actor, Clock, new TenantAccess(), promotions); Packages = new(store, actor, Clock, Billing, quota, new TenantAccess(), promotions);
            approval = new(store, actor, Clock, quota); events = new(store, Clock, Billing);
        }
        public static async Task<Scenario> OpenAsync()
        {
            var raw = Environment.GetEnvironmentVariable("BIZCONNECT_LOCAL_PACKAGE_TEST_CONNECTION");
            if (string.IsNullOrWhiteSpace(raw)) throw new InvalidOperationException("Explicit opt-in BIZCONNECT_LOCAL_PACKAGE_TEST_CONNECTION is required for local rollback tests.");
            var config = new NpgsqlConnectionStringBuilder(raw);
            if (config.Host is not ("localhost" or "127.0.0.1") || (config.Port != 5432 && !(Environment.GetEnvironmentVariable("BIZCONNECT_TEST_ISOLATED") == "true" && config.Username == "company_test_user")) || config.Database != "company_membership_db" || config.SearchPath != "public")
                throw new InvalidOperationException("Only existing localhost:5432/company_membership_db/public is allowed.");
            config.IncludeErrorDetail = false; config.Pooling = false; config.CommandTimeout = 15;
            var db = new CompanyMembershipDbContext(new DbContextOptionsBuilder<CompanyMembershipDbContext>().UseNpgsql(config.ConnectionString).Options);
            try
            {
                var transaction = await db.Database.BeginTransactionAsync();
                var f = new Scenario(config.ConnectionString, db, transaction);
                await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '5s'");
                db.Add(new Company { CompanyId = f.Company, TaxId = "ROLLBACK_" + f.Company.ToString("N"), LegalName = "Rollback company", DisplayName = "Rollback company", Status = CompanyStatus.ACTIVE, CreatedAt = f.Clock.GetUtcNow(), UpdatedAt = f.Clock.GetUtcNow() });
                db.Add(new BusinessRegistration { RegistrationId = Guid.NewGuid(), CompanyId = f.Company, ApplicantAccountId = Guid.NewGuid(), Status = BusinessRegistrationStatus.APPROVED, CreatedAt = f.Clock.GetUtcNow(), UpdatedAt = f.Clock.GetUtcNow(), ReviewedAt = f.Clock.GetUtcNow() });
                db.Add(new MembershipApplication { ApplicationId = f.Application, TenantId = f.Tenant, CompanyId = f.Company, Status = MembershipApplicationStatus.SUBMITTED, CreatedAt = f.Clock.GetUtcNow(), UpdatedAt = f.Clock.GetUtcNow(), SubmittedAt = f.Clock.GetUtcNow(), SubmittedByAccountId = Guid.NewGuid() });
                await db.SaveChangesAsync(); return f;
            }
            catch { await db.DisposeAsync(); throw; }
        }
        public async Task<Membership> ApproveAsync() => (await approval.ApproveAsync(Tenant, Application, new() { Version = 0 }, default)).Membership;
        public async Task<Membership> ReloadAsync(Membership member) { await Db.Entry(member).ReloadAsync(); return member; }
        public Task<BillingEventResult> EventAsync(PackagePurchaseResult purchase, string status, Guid? invoice = null, DateTimeOffset? occurred = null)
        {
            var term = purchase.Purchase.Subscription; var at = occurred ?? Clock.GetUtcNow();
            var payload = new InvoiceStatusChangedV1(invoice ?? term.BillingInvoiceId!.Value, "MEMBERSHIP_FEE", term.SubscriptionId, Tenant, "COMPANY", Company, "TENANT", Tenant, "ISSUED", status, at);
            var delivery = Guid.NewGuid(); Deliveries.Add(delivery);
            return events.HandleVerifiedBillingAsync(new(delivery, MembershipBillingRules.StatusChanged, 1, JsonSerializer.Serialize(payload, new JsonSerializerOptions(JsonSerializerDefaults.Web)), at), default);
        }
        public async ValueTask DisposeAsync()
        {
            try { await transaction.RollbackAsync(); }
            finally { await transaction.DisposeAsync(); await Db.DisposeAsync(); }
            await using var check = new CompanyMembershipDbContext(new DbContextOptionsBuilder<CompanyMembershipDbContext>().UseNpgsql(connection).Options);
            Assert.False(await check.Companies.AnyAsync(x => x.CompanyId == Company));
            Assert.False(await check.Memberships.AnyAsync(x => x.TenantId == Tenant));
            Assert.False(await check.MembershipPackages.AnyAsync(x => x.TenantId == Tenant));
        }
    }

    // Only transaction ownership is adapted for this test: service boundaries use
    // savepoints inside the outer rollback. All other operations use CompanyStore.
    // This does NOT assert cross-connection concurrency or HTTP/S2S authorization.
    public class RollbackStore : DispatchProxy
    {
        private CompanyStore store = null!;
        private CompanyMembershipDbContext db = null!;
        private IDbContextTransaction transaction = null!;
        public void Initialize(CompanyMembershipDbContext db, IDbContextTransaction transaction)
        { this.db = db; this.transaction = transaction; store = new(db); }
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (method!.Name is "SerializedAsync" or "TransactionAsync")
            {
                var serialized = method.Name == "SerializedAsync";
                return typeof(RollbackStore).GetMethod(nameof(BoundaryAsync))!.MakeGenericMethod(method.GetGenericArguments()).Invoke(this,
                    [serialized ? (Guid?)args![0] : null, args![serialized ? 1 : 0], args[^1]]);
            }
            try { return method.Invoke(store, args); }
            catch (TargetInvocationException error) when (error.InnerException is not null)
            { ExceptionDispatchInfo.Capture(error.InnerException).Throw(); throw; }
        }
        public async Task<T> BoundaryAsync<T>(Guid? key, Func<Task<T>> operation, CancellationToken ct)
        {
            var name = "package_" + Guid.NewGuid().ToString("N");
            await transaction.CreateSavepointAsync(name, ct);
            try
            {
                if (key is { } id)
                {
                    var lockKey = BinaryPrimitives.ReadInt64LittleEndian(id.ToByteArray());
                    await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({lockKey})", ct);
                }
                var result = await operation(); await transaction.ReleaseSavepointAsync(name, ct); return result;
            }
            catch { await transaction.RollbackToSavepointAsync(name, ct); throw; }
        }
    }
    private sealed class Clock : TimeProvider
    {
        private readonly DateTimeOffset now = new(DateTimeOffset.UtcNow.UtcTicks / 10 * 10, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => now;
    }
    private sealed class Actor(Guid company, Guid tenant) : IBusinessActor
    {
        public Guid AccountId { get; } = Guid.NewGuid();
        public Task OwnerAsync(Guid id, CancellationToken ct) { Rules.Require(id == company, 403, "DENIED"); return Task.CompletedTask; }
        public Task AssociationAsync(Guid id, CancellationToken ct) { Rules.Require(id == tenant, 403, "DENIED"); return Task.CompletedTask; }
        public Task ApplicantAsync(CancellationToken ct) => Task.CompletedTask;
        public Task SuperAdminAsync(CancellationToken ct) => throw new InvalidOperationException();
    }
    private sealed class TenantAccess : ITargetTenantValidation { public Task<TargetTenantState> ValidateAsync(Guid id, CancellationToken ct) => Task.FromResult(TargetTenantState.ACTIVE); }
    private sealed class UnlimitedQuota : IPlatformMembershipQuota { public Task<decimal?> LimitAsync(Guid id, CancellationToken ct) => Task.FromResult<decimal?>(null); }
    private sealed class NoDocuments : IDocumentStorage
    {
        public Task<StoredDocument> PutAsync(string kind, Guid id, Stream content, string contentType, CancellationToken ct) => throw new InvalidOperationException();
        public Task<DocumentDownload> ReadAsync(string kind, Guid id, string key, string checksum, string fileName, CancellationToken ct) => throw new InvalidOperationException();
        public Task DeleteAsync(string kind, Guid id, string key, CancellationToken ct) => throw new InvalidOperationException();
    }
    private sealed class Billing : IBillingMembershipFeeClient
    {
        private readonly Dictionary<Guid, BillingInvoiceReference> invoices = [];
        public int Creates; public MembershipFeeInvoiceRequestV1? Last; public string Status = "ISSUED"; public bool Unavailable;
        public Task SetPaymentHoldAsync(Guid tenant, Guid company, bool held, CancellationToken ct) => Task.CompletedTask;
        public Task<BillingInvoiceReference?> FindBySourceAsync(Guid tenant, Guid id, CancellationToken ct)
        {
            if (Unavailable) throw new BusinessException(503, "BILLING_UNAVAILABLE");
            return Task.FromResult(invoices.TryGetValue(id, out var invoice) ? invoice with { Status = Status } : null);
        }
        public Task<BillingInvoiceReference> CreateAsync(MembershipFeeInvoiceRequestV1 request, CancellationToken ct)
        {
            Last = request; Creates++;
            var invoice = new BillingInvoiceReference(Guid.NewGuid(), request.TenantId, "MEMBERSHIP_FEE", request.MembershipFeeObligationId, "COMPANY", request.CompanyId, "TENANT", request.TenantId, request.DueAt, Status);
            invoices.Add(request.MembershipFeeObligationId, invoice); return Task.FromResult(invoice);
        }
    }
}

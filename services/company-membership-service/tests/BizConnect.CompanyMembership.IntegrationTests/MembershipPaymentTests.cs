using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipBilling;
using BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingStatusHandleVerifiedBilling;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Messaging;
using BizConnect.CompanyMembership.Infrastructure.Persistence.Stores;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests;
// Feature 8 "Company registration and membership" of the Test Report.
public sealed class MembershipPaymentTests(CompanyDatabase fixture) : IClassFixture<CompanyDatabase>
{
    [Fact]
    public async Task RenewalTrainingReadsOnlyMaturePaidTermsOfTheRequestedTenant()
    {
        var purchase = await Seed();
        var now = DateTimeOffset.UtcNow;
        var end = now.AddDays(-60);
        await using var db = fixture.Open();
        var old = await db.MembershipPackageSubscriptions.SingleAsync(x => x.SubscriptionId == purchase.Term.SubscriptionId);
        old.Status = PackageSubscriptionStatus.PAID; old.StartsAt = end.AddYears(-1); old.EndsAt = end; old.CreatedAt = old.StartsAt.Value;
        var next = new MembershipPackageSubscription { SubscriptionId = Guid.NewGuid(), MembershipId = old.MembershipId,
            PackageVersionId = old.PackageVersionId, ClientRequestId = Guid.NewGuid(), BillingInvoiceId = Guid.NewGuid(),
            Status = PackageSubscriptionStatus.PAID, StartsAt = end, EndsAt = end.AddYears(1), DueAt = end,
            CreatedAt = end.AddDays(-1), Operation = MembershipPackageOperation.RENEW };
        db.Add(next);
        await db.SaveChangesAsync();
        var reader = new EngagementRenewalStore(db);
        var query = new BizConnect.CompanyMembership.Application.Features.Insights.Queries.ReadEngagementRenewalOutcomes.ReadEngagementRenewalOutcomesQuery(
            purchase.Member.TenantId, now.AddYears(-2), now);
        var handler = new BizConnect.CompanyMembership.Application.Features.Insights.Queries.ReadEngagementRenewalOutcomes.ReadEngagementRenewalOutcomesQueryHandler(reader);
        Assert.Equal(0, Assert.Single((await handler.Handle(query, default)).Items).NonRenewal);
        Assert.Empty((await handler.Handle(query with { TenantId = Guid.NewGuid() }, default)).Items);
        next.Status = PackageSubscriptionStatus.PENDING; next.StartsAt = null; next.EndsAt = null;
        await db.SaveChangesAsync();
        Assert.Equal(1, Assert.Single((await handler.Handle(query, default)).Items).NonRenewal);
        old.EndsAt = now.AddDays(-29);
        await db.SaveChangesAsync();
        Assert.Empty((await handler.Handle(query, default)).Items);
    }

    private sealed class Billing(BillingInvoiceReference current) : IBillingMembershipFeeClient
    {
        public Task<BillingInvoiceReference> CreateAsync(MembershipFeeInvoiceRequestV1 input, CancellationToken ct) => throw new InvalidOperationException("Consumer must not create an invoice");
        public Task<BillingInvoiceReference?> FindBySourceAsync(Guid tenant, Guid source, CancellationToken ct)
        {
            Assert.Equal(current.TenantId, tenant);
            Assert.Equal(current.SourceId, source);
            return Task.FromResult<BillingInvoiceReference?>(current);
        }
    }

    private sealed record Purchase(Membership Member, MembershipPackageSubscription Term, BillingInvoiceReference Invoice);
    private async Task<Purchase> Seed()
    {
        var now = DateTimeOffset.UtcNow.AddMinutes(-2);
        var tenant = Guid.NewGuid();
        var company = new Company
        {
            CompanyId = Guid.NewGuid(),
            TaxId = Random.Shared.NextInt64(1000000000, 9999999999).ToString(),
            LegalName = "Integration company",
            DisplayName = "Integration company",
            Status = CompanyStatus.ACTIVE,
            CreatedAt = now,
            UpdatedAt = now
        };
        var package = new MembershipPackage
        {
            PackageId = Guid.NewGuid(),
            TenantId = tenant,
            Code = "IT-" + Guid.NewGuid().ToString("N"),
            Name = "Integration package",
            Status = ActiveStatus.ACTIVE,
            CreatedAt = now,
            UpdatedAt = now
        };
        var version = new MembershipPackageVersion
        {
            PackageVersionId = Guid.NewGuid(),
            PackageId = package.PackageId,
            Version = 1,
            Name = package.Name,
            Price = 10000,
            BillingCycle = "MONTHLY",
            CreatedAt = now
        };
        var member = new Membership
        {
            MembershipId = Guid.NewGuid(),
            TenantId = tenant,
            CompanyId = company.CompanyId,
            PackageId = package.PackageId,
            SourceType = MembershipSourceType.APPLICATION,
            SourceId = Guid.NewGuid(),
            Status = MembershipStatus.PENDING_FEE,
            CreatedAt = now,
            UpdatedAt = now
        };
        var invoiceId = Guid.NewGuid();
        var term = new MembershipPackageSubscription
        {
            SubscriptionId = Guid.NewGuid(),
            MembershipId = member.MembershipId,
            PackageVersionId = version.PackageVersionId,
            ClientRequestId = Guid.NewGuid(),
            BillingInvoiceId = invoiceId,
            DueAt = now.AddDays(1),
            CreatedAt = now,
            Operation = MembershipPackageOperation.PURCHASE
        };
        member.BillingInvoiceId = invoiceId;
        await using (var db = fixture.Open())
        {
            db.AddRange(company, package, version, member, term);
            await db.SaveChangesAsync();
        }

        return new(member, term, new(invoiceId, tenant, "MEMBERSHIP_FEE", term.SubscriptionId, "COMPANY", company.CompanyId, "TENANT", tenant, term.DueAt, "PAID"));
    }

    private static BillingInvoiceEvent Message(Purchase p, string status = "PAID", Guid? tenant = null, DateTimeOffset? occurred = null, Guid? payer = null)
    {
        var at = occurred ?? DateTimeOffset.UtcNow.AddSeconds(-5);
        var payload = new InvoiceStatusChangedV1(p.Invoice.InvoiceId, "MEMBERSHIP_FEE", p.Term.SubscriptionId, tenant ?? p.Member.TenantId, "COMPANY", payer ?? p.Member.CompanyId, "TENANT", p.Member.TenantId, "ISSUED", status, at);
        return new(Guid.NewGuid(), MembershipBillingRules.StatusChanged, 1, JsonSerializer.Serialize(payload, new JsonSerializerOptions(JsonSerializerDefaults.Web)), at);
    }

    private async Task<BillingEventResult> Handle(Purchase p, BillingInvoiceEvent message)
    {
        await using var db = fixture.Open();
        var store = new CompanyStore(db);
        var services = new ServiceCollection();
        services.AddSingleton<ICompanyDataStore>(store);
        services.AddSingleton<IMembershipStore>(new MembershipStore(db, store));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IBillingMembershipFeeClient>(new Billing(p.Invoice));
        services.AddScoped<BizConnect.CompanyMembership.Application.Features.MembershipBilling.BillingInvoiceStatusHandlerActions>();
        services.AddMediatR(c => c.RegisterServicesFromAssembly(typeof(BillingStatusHandleVerifiedBillingCommand).Assembly));
        using var provider = services.BuildServiceProvider();
        return await provider.GetRequiredService<IMediator>().Send(new BillingStatusHandleVerifiedBillingCommand(message), default);
    }

    [Fact(DisplayName = "IT-COMPANY-001: Concurrent and replayed PAID events activate the package term once; an older VOID cannot reverse it")]
    public async Task IT_COMPANY_001_PaidEventActivatesTermOnce()
    {
        var p = await Seed();
        var first = Message(p);
        var second = first with
        {
            EventId = Guid.NewGuid()
        };
        var results = await Task.WhenAll(Handle(p, first), Handle(p, second));
        Assert.All(results, x => Assert.True(x.Processed, x.ErrorCode));
        await using var before = fixture.Open();
        var paid = await before.MembershipPackageSubscriptions.SingleAsync(x => x.SubscriptionId == p.Term.SubscriptionId);
        var end = paid.EndsAt;
        Assert.True((await Handle(p, first)).Duplicate);
        Assert.True((await Handle(p, Message(p, "VOID", occurred: p.Term.CreatedAt.AddSeconds(1)))).Processed);
        await using var read = fixture.Open();
        var term = await read.MembershipPackageSubscriptions.SingleAsync(x => x.SubscriptionId == p.Term.SubscriptionId);
        Assert.Equal(PackageSubscriptionStatus.PAID, term.Status);
        Assert.Equal(end, term.EndsAt);
        Assert.Equal(MembershipStatus.ACTIVE, (await read.Memberships.SingleAsync(x => x.MembershipId == p.Member.MembershipId)).Status);
        Assert.Equal(1, await read.MembershipHistories.CountAsync(x => x.MembershipId == p.Member.MembershipId && x.EventType == "PACKAGE_PAID"));
        Assert.Equal(1, await read.OutboxMessages.CountAsync(x => x.AggregateId == p.Member.MembershipId && x.EventType == "company.membership.activated.v1"));
        Assert.Equal(1, await read.InboxMessages.CountAsync(x => x.EventId == first.EventId));
    }

    [Fact(DisplayName = "IT-COMPANY-002: A PAID event naming another association is kept as failed and grants no membership")]
    public async Task IT_COMPANY_002_PaidEventForOtherAssociationIsRejected()
    {
        var p = await Seed();
        var message = Message(p, tenant: Guid.NewGuid());
        var result = await Handle(p, message);
        Assert.False(result.Processed);
        Assert.Equal("BILLING_EVENT_CORRELATION_MISMATCH", result.ErrorCode);
        var wrongMember = Message(p, payer: Guid.NewGuid());
        var other = await Handle(p, wrongMember);
        Assert.False(other.Processed);
        Assert.Equal("BILLING_EVENT_CORRELATION_MISMATCH", other.ErrorCode);
        await using var read = fixture.Open();
        Assert.Equal(PackageSubscriptionStatus.PENDING, (await read.MembershipPackageSubscriptions.SingleAsync(x => x.SubscriptionId == p.Term.SubscriptionId)).Status);
        Assert.Equal(MembershipStatus.PENDING_FEE, (await read.Memberships.SingleAsync(x => x.MembershipId == p.Member.MembershipId)).Status);
        Assert.Equal(InboxStatus.FAILED, (await read.InboxMessages.SingleAsync(x => x.EventId == message.EventId)).Status);
        Assert.Equal(InboxStatus.FAILED, (await read.InboxMessages.SingleAsync(x => x.EventId == wrongMember.EventId)).Status);
        Assert.False(await read.MembershipHistories.AnyAsync(x => x.MembershipId == p.Member.MembershipId && x.EventType == "PACKAGE_PAID"));
        Assert.False(await read.OutboxMessages.AnyAsync(x => x.AggregateId == p.Member.MembershipId && x.EventType == "company.membership.activated.v1"));
    }
}

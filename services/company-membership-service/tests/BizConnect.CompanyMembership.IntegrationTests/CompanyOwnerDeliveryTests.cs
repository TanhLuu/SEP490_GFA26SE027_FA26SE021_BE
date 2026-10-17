using System.Text.Json;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Business;
using BizConnect.CompanyMembership.Infrastructure.Delivery;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class CompanyOwnerDeliveryTests(PostgreSqlFixture fixture)
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }
    private sealed class Iam : IIamCompanyOwnerClient
    {
        public List<CompanyOwnerAccessCommand> Calls { get; } = [];
        public bool Fail { get; set; }
        public Func<Task>? DuringCall { get; set; }
        public async Task<CompanyOwnerAccessResult> ExecuteAsync(CompanyOwnerAccessCommand command, CancellationToken ct)
        {
            Calls.Add(command);
            if (DuringCall is not null) await DuringCall();
            if (Fail) throw new BusinessException(503, "IAM_OWNER_UNAVAILABLE");
            return new("ACTIVE", Calls.Count > 1, Guid.NewGuid());
        }
    }
    private sealed class Actor : IBusinessActor
    {
        public Guid AccountId { get; } = Guid.NewGuid();
        public Task ApplicantAsync(CancellationToken ct) => Task.CompletedTask;
        public Task SuperAdminAsync(CancellationToken ct) => Task.CompletedTask;
        public Task OwnerAsync(Guid companyId, CancellationToken ct) => throw new NotSupportedException();
        public Task AssociationAsync(Guid tenantId, CancellationToken ct) => throw new NotSupportedException();
    }

    [Fact]
    public async Task Approval_commits_exact_owner_evidence_then_retries_without_an_open_transaction()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        var clock = new Clock(); var actor = new Actor(); var iam = new Iam { Fail = true };
        await using var db = database.OpenContext();
        var registration = new RegistrationService(new CompanyStore(db), actor, clock, TestDocuments.Shared);
        var view = await registration.CreateAsync(new() { Email = "business@example.test", Phone = "0901234567", Address = "Registered address", FoundedDate = new DateOnly(2019, 1, 1), Description = "Business introduction", TaxId = "1234567890", LegalName = "Legal", DisplayName = "Display" }, default);
        var dispatcher = new CompanyOwnerOutboxDispatcher(db, iam, clock);
        Assert.False(await dispatcher.DispatchOneAsync(default)); // Draft never provisions.
        db.Add(await TestDocuments.LegalAsync(view.Registration.RegistrationId)); await db.SaveChangesAsync();
        foreach (var target in new[] { BusinessRegistrationStatus.SUBMITTED, BusinessRegistrationStatus.UNDER_REVIEW, BusinessRegistrationStatus.APPROVED })
            view = await registration.TransitionAsync(view.Registration.RegistrationId, target,
                new() { Version = view.Registration.Version }, target != BusinessRegistrationStatus.SUBMITTED, false, default);
        iam.DuringCall = () => { Assert.Null(db.Database.CurrentTransaction); return Task.CompletedTask; };
        Assert.True(await dispatcher.DispatchOneAsync(default));
        var first = Assert.Single(iam.Calls);
        Assert.Equal(actor.AccountId, first.AccountId); Assert.Equal(view.Company.CompanyId, first.CompanyId);
        Assert.Equal(view.Company.Version, first.LifecycleVersion); Assert.Equal("ACTIVATE", first.Action);
        var failed = await db.OutboxMessages.AsNoTracking().SingleAsync();
        Assert.Equal(OutboxStatus.FAILED, failed.Status); Assert.Equal(1, failed.RetryCount);
        Assert.NotNull(failed.NextAttemptAt); Assert.Null(failed.ClaimToken); Assert.Null(failed.LeaseUntil);
        Assert.Equal(CompanyStatus.ACTIVE, (await db.Companies.AsNoTracking().SingleAsync()).Status);
        Assert.False(await dispatcher.DispatchOneAsync(default));
        clock.Now = clock.Now.AddSeconds(6); iam.Fail = false;
        Assert.True(await dispatcher.DispatchOneAsync(default));
        Assert.Equal(first, iam.Calls[1]);
        Assert.Equal(OutboxStatus.PUBLISHED, (await db.OutboxMessages.AsNoTracking().SingleAsync()).Status);
        Assert.False(await dispatcher.DispatchOneAsync(default));
    }

    [Fact]
    public async Task Lost_acknowledgement_expired_lease_and_legacy_approval_keep_the_same_command()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        var clock = new Clock(); var iam = new Iam(); var account = Guid.NewGuid(); var company = Guid.NewGuid(); var registration = Guid.NewGuid();
        // PostgreSQL rounds to microseconds. The payload may retain .NET tick precision.
        var now = clock.Now;
        await using (var setup = database.OpenContext())
        {
            setup.Add(new Company { CompanyId = company, TaxId = "legacy-owner", LegalName = "Legal", DisplayName = "Display",
                Status = CompanyStatus.ACTIVE, VerifiedAt = now, CreatedAt = now, UpdatedAt = now, Version = 1 });
            setup.Add(new BusinessRegistration { RegistrationId = registration, CompanyId = company, ApplicantAccountId = account,
                Status = BusinessRegistrationStatus.APPROVED, ReviewedAt = now, CreatedAt = now, UpdatedAt = now });
            setup.Add(new OutboxMessage { EventId = Guid.NewGuid(), EventType = "BusinessRegistrationApproved", AggregateType = "BusinessRegistration",
                AggregateId = registration, PayloadVersion = 1, Payload = JsonSerializer.Serialize(new { registrationId = registration,
                    companyId = company, applicantAccountId = account, approvedAt = now }), OccurredAt = now, Status = OutboxStatus.PENDING });
            await setup.SaveChangesAsync();
        }
        await using var db = database.OpenContext();
        // The remote effect succeeds; a worker disappears before it can acknowledge its outbox lease.
        iam.DuringCall = () => { clock.Now = clock.Now.AddSeconds(61); return Task.CompletedTask; };
        var dispatcher = new CompanyOwnerOutboxDispatcher(db, iam, clock);
        Assert.True(await dispatcher.DispatchOneAsync(default));
        Assert.Equal(OutboxStatus.PENDING, (await db.OutboxMessages.AsNoTracking().SingleAsync()).Status);
        iam.DuringCall = null;
        Assert.True(await dispatcher.DispatchOneAsync(default));
        Assert.Equal(iam.Calls[0], iam.Calls[1]);
        Assert.Equal(OutboxStatus.PUBLISHED, (await db.OutboxMessages.AsNoTracking().SingleAsync()).Status);
    }

    [Fact]
    public async Task Invalid_owner_or_company_evidence_is_quarantined_without_calling_IAM()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        await using var db = database.OpenContext();
        db.Add(new OutboxMessage { EventId = Guid.NewGuid(), EventType = "BusinessRegistrationApproved", AggregateType = "BusinessRegistration",
            AggregateId = Guid.NewGuid(), PayloadVersion = 1, Payload = "{}", OccurredAt = DateTimeOffset.UtcNow, Status = OutboxStatus.PENDING });
        await db.SaveChangesAsync();
        var iam = new Iam(); var dispatcher = new CompanyOwnerOutboxDispatcher(db, iam, TimeProvider.System);
        Assert.True(await dispatcher.DispatchOneAsync(default)); Assert.Empty(iam.Calls);
        var row = await db.OutboxMessages.AsNoTracking().SingleAsync();
        Assert.Equal(OutboxStatus.FAILED, row.Status); Assert.Null(row.NextAttemptAt);
        Assert.Equal("INVALID_OWNER_EVIDENCE", row.LastError);
    }
}

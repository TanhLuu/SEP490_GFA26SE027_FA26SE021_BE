using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

public sealed class AiAssistantQuotaTests
{
    private sealed class Client : IAiAssistantClient
    {
        public bool Fail, NoEvidence; public int Calls;
        public Task<object> SendAsync(AiAssistantOperation operation, Guid tenant, Guid actor, Guid? conversation, AiAssistantInput? input, CancellationToken ct, AiAnswerDeltaSink? onDelta = null, AiAssistantOwnerScope? ownerScope = null)
        {
            Calls++; if (Fail) throw new BusinessException(409, "AI_IDEMPOTENCY_CONFLICT");
            return Task.FromResult<object>(new AiAnswerView(NoEvidence ? null : Guid.NewGuid(), "SUCCEEDED", "Answer", false,
                null, null, null, NoEvidence ? 0 : 1, NoEvidence: NoEvidence));
        }
    }
    private sealed class Fixture
    {
        public MembershipBenefitTests.Store Store = new(); public Client Client = new();
        public Guid Tenant = Guid.NewGuid(), Company = Guid.NewGuid(), Conversation = Guid.NewGuid();
        public AiAssistantHandler Handler;
        public Fixture()
        {
            var member = new Membership { MembershipId = Guid.NewGuid(), TenantId = Tenant, CompanyId = Company, Status = MembershipStatus.ACTIVE, CreatedAt = DateTimeOffset.UtcNow.AddDays(-2) };
            var term = new MembershipPackageSubscription { SubscriptionId = Guid.NewGuid(), MembershipId = member.MembershipId,
                PackageVersionId = Guid.NewGuid(), Status = "PAID", StartsAt = DateTimeOffset.UtcNow.AddDays(-1), EndsAt = DateTimeOffset.UtcNow.AddMonths(1) };
            Store.Rows.AddRange([new Company { CompanyId = Company, Status = CompanyStatus.ACTIVE }, member, term,
                new MembershipBenefitDefinition { Code = "AI_ASSISTANT_QUESTION", EnforcedBy = "company-membership-service", MeasureKind = BenefitMeasureKind.COUNTER, ResetPeriod = BenefitResetPeriod.MONTH },
                new MembershipPackageVersionBenefit { PackageVersionId = term.PackageVersionId, BenefitCode = "AI_ASSISTANT_QUESTION", Included = true, LimitValue = 1, MeasureKind = BenefitMeasureKind.COUNTER, ResetPeriod = BenefitResetPeriod.MONTH }]);
            var actor = new MembershipBenefitTests.Actor();
            Handler = new(actor, Store, Client, TimeProvider.System, new(Store, actor, TimeProvider.System, new(TimeZoneInfo.Utc), new Tenant()));
        }
        public AiAssistantCommand Request(Guid id) => new(AiAssistantOperation.Answer, Tenant, Company, Conversation, new("Question", id));
        public long Used => Store.Rows.OfType<MembershipBenefitUsage>().Sum(x => x.Quantity);
    }
    [Fact] public async Task SuccessConsumesOnce_ConflictingReplayCannotReleaseOriginal_AndLimitStopsDelivery()
    {
        var f = new Fixture(); var request = f.Request(Guid.NewGuid());
        await f.Handler.Handle(request, default); await f.Handler.Handle(request, default); Assert.Equal(1, f.Used);
        f.Client.Fail = true;
        await Assert.ThrowsAsync<BusinessException>(() => f.Handler.Handle(request, default)); Assert.Equal(1, f.Used);
        await Assert.ThrowsAsync<BusinessException>(() => f.Handler.Handle(f.Request(Guid.NewGuid()), default)); Assert.Equal(3, f.Client.Calls);
    }
    [Fact] public async Task FailedFreshAttemptAndNoEvidenceCompensate_EachRetryCanReleaseItsOwnReservation()
    {
        var f = new Fixture(); var request = f.Request(Guid.NewGuid()); f.Client.Fail = true;
        await Assert.ThrowsAsync<BusinessException>(() => f.Handler.Handle(request, default)); Assert.Equal(0, f.Used);
        await Assert.ThrowsAsync<BusinessException>(() => f.Handler.Handle(request, default)); Assert.Equal(0, f.Used);
        f.Client.Fail = false; f.Client.NoEvidence = true;
        await f.Handler.Handle(request, default); Assert.Equal(0, f.Used);
        f.Client.NoEvidence = false; await f.Handler.Handle(request, default); Assert.Equal(1, f.Used);
    }
    [Theory]
    [InlineData(AiAssistantOperation.Create)]
    [InlineData(AiAssistantOperation.Answer)]
    [InlineData(AiAssistantOperation.Deactivate)]
    public async Task TenantAloneCannotUseBusinessAssistant(AiAssistantOperation operation)
    {
        var f = new Fixture();
        var error = await Assert.ThrowsAsync<BusinessException>(() => f.Handler.Handle(
            new(operation, f.Tenant, Guid.Empty, f.Conversation, new("Question", Guid.NewGuid())), default));
        Assert.Equal("INVALID_COMPANY_ID", error.Code);
        Assert.Equal(0, f.Client.Calls);
        Assert.Equal(0, f.Used);
    }
    [Fact] public async Task EditingPackagePublishesNewLimitWithoutChangingThePurchasedVersion()
    {
        var f = new Fixture(); var term = f.Store.Rows.OfType<MembershipPackageSubscription>().Single();
        var old = f.Store.Rows.OfType<MembershipPackageVersionBenefit>().Single();
        var package = new MembershipPackage { PackageId = Guid.NewGuid(), TenantId = f.Tenant, Code = "PLAN", Name = "Before",
            BillingCycle = "MONTHLY", CurrentVersion = 1, CurrentVersionId = term.PackageVersionId, Status = ActiveStatus.ACTIVE };
        f.Store.Rows.Add(package);
        var actor = new MembershipBenefitTests.Actor();
        var catalog = new MembershipCatalogService(f.Store, actor, TimeProvider.System, new Tenant(),
            new MembershipPromotionService(f.Store, actor, TimeProvider.System));
        await catalog.WritePackageAsync(f.Tenant, package.PackageId, new() { Code = "PLAN", Name = "After", Price = 100000,
            BillingCycle = "MONTHLY", BenefitLimits = [new("AI_ASSISTANT_QUESTION", true, 5)] }, default);
        Assert.Equal(1, old.LimitValue); Assert.Equal(5, f.Store.Rows.OfType<MembershipPackageVersionBenefit>().Single(x => x.PackageVersionId == package.CurrentVersionId).LimitValue);
        Assert.Equal(old.PackageVersionId, term.PackageVersionId);
    }
    private sealed class Tenant : ITargetTenantValidation { public Task<TargetTenantState> ValidateAsync(Guid tenant, CancellationToken ct) => Task.FromResult(TargetTenantState.ACTIVE); }
}

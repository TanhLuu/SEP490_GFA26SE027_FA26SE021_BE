using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

public sealed class AiAssistantQuotaTests
{
    private sealed class Client : IAiAssistantClient
    {
        public int MaximumChars = 8000;
        public Task<int> MaxQuestionCharsAsync(Guid tenant, CancellationToken ct) => Task.FromResult(MaximumChars);
        public bool Fail, NoEvidence; public int Calls;
        public Task<object> SendAsync(AiAssistantOperation operation, Guid tenant, Guid actor, Guid? conversation, AiAssistantInput? input, CancellationToken ct, AiAnswerDeltaSink? onDelta = null, AiAssistantOwnerScope? ownerScope = null)
        {
            Calls++; if (Fail) throw new BusinessException(409, "AI_IDEMPOTENCY_CONFLICT");
            return Task.FromResult<object>(new AiAnswerView(NoEvidence ? null : Guid.NewGuid(), "SUCCEEDED", "Answer", false,
                NoEvidence ? 0 : 1, NoEvidence: NoEvidence));
        }
    }
    private sealed class Fixture
    {
        public MembershipBenefitTests.Store Store = new(); public Client Client = new();
        public Guid Tenant = Guid.NewGuid(), Company = Guid.NewGuid(), Conversation = Guid.NewGuid();
        public AiAssistantHandler Handler;
        public AiUsageFixture Quota = new();
        public Fixture()
        {
            var member = new Membership { MembershipId = Guid.NewGuid(), TenantId = Tenant, CompanyId = Company, Status = MembershipStatus.ACTIVE, CreatedAt = DateTimeOffset.UtcNow.AddDays(-2) };
            var term = new MembershipPackageSubscription { SubscriptionId = Guid.NewGuid(), MembershipId = member.MembershipId,
                PackageVersionId = Guid.NewGuid(), Status = PackageSubscriptionStatus.PAID, StartsAt = DateTimeOffset.UtcNow.AddDays(-1), EndsAt = DateTimeOffset.UtcNow.AddMonths(1) };
            Store.Rows.AddRange([new Company { CompanyId = Company, Status = CompanyStatus.ACTIVE }, member, term,
                new MembershipPackageVersion { PackageVersionId=term.PackageVersionId,AiQuestionsPerMonth=1 }]);
            var actor = new MembershipBenefitTests.Actor();
            Handler = new(actor, Store, Client, TimeProvider.System, new(Store, actor, TimeProvider.System, new Tenant(), Quota));
        }
        public AiAssistantCommand Request(Guid id) => new(AiAssistantOperation.Answer, Tenant, Company, Conversation, new("Question", id));
        public long Used => Store.Rows.OfType<MembershipAllowanceUsage>().Sum(x => x.Quantity);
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
        var old = f.Store.Rows.OfType<MembershipPackageVersion>().Single();
        var package = new MembershipPackage { PackageId = Guid.NewGuid(), TenantId = f.Tenant, Code = "PLAN", Name = "Before",
            BillingCycle = "MONTHLY", CurrentVersion = 1, CurrentVersionId = term.PackageVersionId, Status = ActiveStatus.ACTIVE };
        f.Store.Rows.Add(package);
        var actor = new MembershipBenefitTests.Actor();
        var catalog = new MembershipCatalogService(f.Store, actor, TimeProvider.System, new Tenant(),
            new MembershipPromotionService(f.Store, actor, TimeProvider.System), new AiUsageFixture());
        await catalog.WritePackageAsync(f.Tenant, package.PackageId, new() { Code = "PLAN", Name = "After", Price = 100000,
            BillingCycle = "MONTHLY", AiQuestionsPerMonth=5 }, default);
        Assert.Equal(1, old.AiQuestionsPerMonth); Assert.Equal(5, f.Store.Rows.OfType<MembershipPackageVersion>().Single(x => x.PackageVersionId == package.CurrentVersionId).AiQuestionsPerMonth);
        Assert.Equal(old.PackageVersionId, term.PackageVersionId);
    }
    [Fact] public async Task QuestionLengthFromPolicyRejectsBeforeDeliveryAndConsumption()
    {
        var f = new Fixture(); f.Client.MaximumChars = 3;
        var error = await Assert.ThrowsAsync<BusinessException>(() => f.Handler.Handle(f.Request(Guid.NewGuid()), default));
        Assert.Equal("AI_QUESTION_TOO_LONG", error.Code); Assert.Equal(3, error.MaxQuestionChars);
        Assert.Equal(0, f.Used); Assert.Equal(0, f.Client.Calls);
    }
    [Fact] public async Task LowerSaasAllowanceCapsPurchasedVersionWithoutMutatingIt()
    {
        var f = new Fixture(); var purchased = f.Store.Rows.OfType<MembershipPackageVersion>().Single();
        purchased.AiQuestionsPerMonth = 20; f.Quota.Limit = 1;
        await f.Handler.Handle(f.Request(Guid.NewGuid()), default);
        var error = await Assert.ThrowsAsync<BusinessException>(() => f.Handler.Handle(f.Request(Guid.NewGuid()), default));
        Assert.Equal("MEMBERSHIP_BENEFIT_LIMIT_REACHED", error.Code);
        Assert.Equal(20, purchased.AiQuestionsPerMonth); Assert.Equal(1, f.Used);
    }
    [Fact] public async Task BlankAiLimitInheritsSaasAndSaasZeroNeverGrantsUnlimitedQuestions()
    {
        var f = new Fixture(); var purchased = f.Store.Rows.OfType<MembershipPackageVersion>().Single();
        purchased.AiQuestionsPerMonth = null; f.Quota.Limit = 1;
        await f.Handler.Handle(f.Request(Guid.NewGuid()), default);
        var exhausted = await Assert.ThrowsAsync<BusinessException>(() => f.Handler.Handle(f.Request(Guid.NewGuid()), default));
        Assert.Equal("MEMBERSHIP_BENEFIT_LIMIT_REACHED", exhausted.Code);
        f.Quota.Limit = 0;
        var disabled = await Assert.ThrowsAsync<BusinessException>(() => f.Handler.Handle(f.Request(Guid.NewGuid()), default));
        Assert.Equal("MEMBERSHIP_BENEFIT_NOT_INCLUDED", disabled.Code);
        Assert.Null(purchased.AiQuestionsPerMonth); Assert.Equal(1, f.Used);
    }
    [Theory]
    [InlineData(11L)]
    public async Task AssociationCannotPublishAiQuestionsAboveSaas(long? limit)
    {
        var f = new Fixture(); var actor = new MembershipBenefitTests.Actor();
        var catalog = new MembershipCatalogService(f.Store, actor, TimeProvider.System, new Tenant(),
            new MembershipPromotionService(f.Store, actor, TimeProvider.System), f.Quota);
        var error = await Assert.ThrowsAsync<BusinessException>(() => catalog.WritePackageAsync(f.Tenant, null,
            new() { Code="OVER", Name="Gói kiểm thử", Price=100000, BillingCycle="MONTHLY",
                AiQuestionsPerMonth=limit }, default));
        Assert.Equal("AI_QUESTIONS_EXCEED_SAAS_LIMIT", error.Code);
        Assert.Empty(f.Store.Rows.OfType<MembershipPackage>());
    }
    [Fact] public void MonthlyPeriodStartsAtVietnamMidnightAndNeverProratesJoinDate()
    {
        var now = new DateTimeOffset(2026,10,31,17,0,0,TimeSpan.Zero);
        var (start,end) = MembershipAllowanceFields.Period(PackageAllowances.Find(PackageAllowances.AiQuestions)!,new() { CreatedAt=now.AddDays(-2) },now);
        Assert.Equal(now,start); Assert.Equal(new DateTimeOffset(2026,11,30,17,0,0,TimeSpan.Zero),end);
    }
    [Fact] public async Task VietnamBoundaryKeepsLegacyUtcChargesAndTheirLateCompensations()
    {
        var f = new Fixture(); var member=f.Store.Rows.OfType<Membership>().Single();
        var start=new DateTimeOffset(2026,9,30,17,0,0,TimeSpan.Zero); var end=start.AddMonths(1).AddDays(1);
        var id=Guid.NewGuid();
        f.Store.Rows.AddRange([new MembershipAllowanceUsage { Id=id,TenantId=f.Tenant,MembershipId=member.MembershipId,
            BenefitCode="AI_ASSISTANT_QUESTION",Quantity=1,CreatedAt=start.AddHours(1),PeriodStart=start.AddDays(-30) },
            new MembershipAllowanceUsage { Id=Guid.NewGuid(),TenantId=f.Tenant,MembershipId=member.MembershipId,
            BenefitCode="AI_ASSISTANT_QUESTION",Quantity=1,CreatedAt=start.AddDays(-1),PeriodStart=start.AddDays(-30) }]);
        Assert.Equal(1,await MonthlyQuestionUsage.ReadAsync(f.Store,f.Tenant,member.MembershipId,start,end,default));
        f.Store.Rows.Add(new MembershipAllowanceUsage { Id=Guid.NewGuid(),TenantId=f.Tenant,MembershipId=member.MembershipId,
            BenefitCode="AI_ASSISTANT_QUESTION",Quantity=-1,ReleasesUsageId=id,CreatedAt=end.AddDays(1) });
        Assert.Equal(0,await MonthlyQuestionUsage.ReadAsync(f.Store,f.Tenant,member.MembershipId,start,end,default));
    }
    private sealed class Tenant : ITargetTenantValidation { public Task<TargetTenantState> ValidateAsync(Guid tenant, CancellationToken ct) => Task.FromResult(TargetTenantState.ACTIVE); }
}

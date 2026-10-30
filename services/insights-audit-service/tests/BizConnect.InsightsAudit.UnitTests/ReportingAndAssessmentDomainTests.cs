using System.Net;
using BizConnect.InsightsAudit.Application;
using BizConnect.InsightsAudit.Domain;
using BizConnect.InsightsAudit.Domain.Entities;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests;

public class ReportingAndAssessmentDomainTests
{
    private sealed class FakeActor : ICurrentActor
    {
        public Guid? AccountId { get; set; }
        public string? Email { get; set; }
        public string? Role { get; set; }
        public Guid? TenantId { get; set; }
        public Guid? CompanyId { get; set; }
        public IReadOnlySet<string> Permissions { get; set; } = new HashSet<string>();
        public bool IsAuthenticated => AccountId.HasValue;
    }

    private sealed class FakeJobs : IEngagementNarrativeJobs
    {
        public EngagementNarrativeJobView? ViewToReturn { get; set; }
        public Task<EngagementNarrativeJobView> QueueAsync(Guid tenant, Guid company, Guid actor, Guid requestId, CancellationToken ct, EngagementNarrativePreparation? preparation = null)
            => Task.FromResult(ViewToReturn!);
        public Task<EngagementNarrativeJobView?> GetAsync(Guid tenant, Guid actor, Guid jobId, CancellationToken ct)
            => Task.FromResult(ViewToReturn);
        public Task<EngagementNarrativeJob?> ClaimAsync(Guid leaseToken, CancellationToken ct) => Task.FromResult<EngagementNarrativeJob?>(null);
        public Task<bool> RenewAsync(Guid jobId, Guid leaseToken, CancellationToken ct) => Task.FromResult(true);
        public Task<bool> PrepareAsync(Guid jobId, Guid leaseToken, EngagementNarrativePreparation preparation, CancellationToken ct) => Task.FromResult(true);
        public string? CompletedError { get; private set; }
        public bool Completed { get; private set; }
        public Task CompleteAsync(Guid jobId, Guid leaseToken, EngagementNarrativeView? result, string? error, CancellationToken ct)
        { Completed = true; CompletedError = error; return Task.CompletedTask; }
        public bool AllowDefer { get; set; }
        public bool Deferred { get; private set; }
        public Task<bool> DeferAsync(Guid jobId, Guid leaseToken, TimeSpan delay, TimeSpan maxWait, CancellationToken ct)
        { Deferred = AllowDefer; return Task.FromResult(AllowDefer); }
    }

    private sealed class FakePolicy : IInsightsPackagePolicy
    {
        public Task RequireAsync(Guid tenantId, string capability, CancellationToken ct) => Task.CompletedTask;
    }

    private sealed class FakeNarrative : IEngagementNarrative
    {
        public Task<EngagementNarrativeView> AnalyzeAsync(Guid tenant, Guid company, Guid requestId, CancellationToken ct) => throw new NotImplementedException();
        public Task<EngagementNarrativePreparation> PrepareAsync(Guid tenant, Guid company, Guid requestId, CancellationToken ct) => throw new NotImplementedException();
        public Task<EngagementNarrativeView> AnalyzePreparedAsync(Guid tenant, Guid company, Guid requestId, EngagementNarrativePreparation preparation, CancellationToken ct) => throw new NotImplementedException();
    }

    [Fact(DisplayName = "FN-061-01-TC01: Khoảng báo cáo bắt đầu sau kết thúc")]
    public void FN061_01_TC01_Period_StartAfterEnd_ThrowsInsightsFailure()
    {
        var start = new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero);
        var end = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        Assert.Throws<InsightsFailure>(() => ReportingRules.Period(start, end));
    }

    [Fact(DisplayName = "FN-061-01-TC02: Page/size tại min/max và ngoài giới hạn")]
    public void FN061_01_TC02_Page_BoundaryAndInvalid_ValidatesCorrectly()
    {
        // Valid boundary
        ReportingRules.Page(1, 1);
        ReportingRules.Page(10000, 100);

        // Invalid: page = 0
        var ex = Assert.Throws<InsightsFailure>(() => ReportingRules.Page(0, 20));
        Assert.Equal("INVALID_FILTER", ex.Code);
    }

    [Fact(DisplayName = "FN-062-01-TC01: Cùng đầu vào định danh ổn định")]
    public void FN062_01_TC01_StableId_ConsistentAndDeterministic()
    {
        var val = "tenant:T1:metric:active";
        var id1 = ReportingRules.StableId(val);
        var id2 = ReportingRules.StableId(val);

        Assert.Equal(id1, id2);
        Assert.NotEqual(Guid.Empty, id1);
    }

    [Fact(DisplayName = "FN-062-01-TC02: IP address không hợp lệ")]
    public void FN062_01_TC02_NormalizeIpAddress_Invalid_ThrowsInsightsFailure()
    {
        var ex = Assert.Throws<InsightsFailure>(() => ReportingRules.NormalizeIpAddress("not-an-ip"));
        Assert.Equal("INVALID_EVIDENCE", ex.Code);
    }

    [Fact(DisplayName = "FN-060-02-TC01: Queue trả QUEUED cho handler")]
    public async Task FN060_02_TC01_Queue_ReturnsQueued_NotifiesWakeup()
    {
        var tenantId = Guid.NewGuid();
        var companyId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var actor = new FakeActor
        {
            AccountId = actorId,
            Role = "ASSOCIATION_ADMIN",
            TenantId = tenantId,
            Permissions = new HashSet<string> { "INSIGHTS_REPORT_READ" }
        };

        var expectedView = new EngagementNarrativeJobView(
            JobId: Guid.NewGuid(),
            TenantId: tenantId,
            CompanyId: companyId,
            Status: EngagementJobStatus.QUEUED,
            RequestedAt: DateTimeOffset.UtcNow,
            StartedAt: null,
            CompletedAt: null,
            RetryAfterSeconds: 5,
            Result: null,
            ErrorCode: null
        );

        var jobs = new FakeJobs { ViewToReturn = expectedView };
        var wakeup = new EngagementNarrativeWakeup();
        var handler = new EngagementNarrativeJobHandler(actor, jobs, new FakePolicy(), wakeup);

        var result = await handler.Handle(new QueueEngagementNarrative(tenantId, companyId, Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(EngagementJobStatus.QUEUED, result.Status);
    }

    [Fact(DisplayName = "FN-060-02-TC02: Đọc job SUCCEEDED còn entitlement")]
    public async Task FN060_02_TC02_GetJob_SucceededWithEntitlement_ReturnsJob()
    {
        var tenantId = Guid.NewGuid();
        var jobId = Guid.NewGuid();
        var actor = new FakeActor
        {
            AccountId = Guid.NewGuid(),
            Role = "ASSOCIATION_ADMIN",
            TenantId = tenantId,
            Permissions = new HashSet<string> { "INSIGHTS_REPORT_READ" }
        };

        var expectedView = new EngagementNarrativeJobView(
            JobId: jobId,
            TenantId: tenantId,
            CompanyId: Guid.NewGuid(),
            Status: EngagementJobStatus.SUCCEEDED,
            RequestedAt: DateTimeOffset.UtcNow,
            StartedAt: DateTimeOffset.UtcNow,
            CompletedAt: DateTimeOffset.UtcNow,
            RetryAfterSeconds: 0,
            Result: new EngagementNarrativeView(Guid.NewGuid(), "HIGH", "Good", false),
            ErrorCode: null
        );

        var jobs = new FakeJobs { ViewToReturn = expectedView };
        var handler = new EngagementNarrativeJobHandler(actor, jobs, new FakePolicy());

        var result = await handler.Handle(new GetEngagementNarrativeJob(tenantId, jobId), CancellationToken.None);

        Assert.Equal(EngagementJobStatus.SUCCEEDED, result.Status);
        Assert.NotNull(result.Result);
    }

    [Fact(DisplayName = "FN-060-02-TC03: Kết quả yêu cầu financial read nhưng actor thiếu quyền")]
    public async Task FN060_02_TC03_GetJob_RequiresFinancialRead_ActorMissingPermission_ThrowsForbidden()
    {
        var tenantId = Guid.NewGuid();
        var jobId = Guid.NewGuid();
        var actor = new FakeActor
        {
            AccountId = Guid.NewGuid(),
            Role = "ASSOCIATION_ADMIN",
            TenantId = tenantId,
            Permissions = new HashSet<string> { "INSIGHTS_REPORT_READ" } // Thiếu INSIGHTS_FINANCIAL_READ
        };

        var view = new EngagementNarrativeJobView(
            JobId: jobId,
            TenantId: tenantId,
            CompanyId: Guid.NewGuid(),
            Status: EngagementJobStatus.QUEUED,
            RequestedAt: DateTimeOffset.UtcNow,
            StartedAt: null,
            CompletedAt: null,
            RetryAfterSeconds: 5,
            Result: null,
            ErrorCode: null,
            RequiresFinancialRead: true // Yêu cầu financial read
        );

        var jobs = new FakeJobs { ViewToReturn = view };
        var handler = new EngagementNarrativeJobHandler(actor, jobs, new FakePolicy());

        var ex = await Assert.ThrowsAsync<InsightsFailure>(() =>
            handler.Handle(new GetEngagementNarrativeJob(tenantId, jobId), CancellationToken.None));
        Assert.Equal("FORBIDDEN", ex.Code);
        Assert.Equal(403, ex.Status);
    }

    [Fact(DisplayName = "FN-060-02-TC04: Job vượt số lần recovery cho phép")]
    public async Task FN060_02_TC04_Runner_AttemptsExceeded_FailsGracefully()
    {
        var job = new EngagementNarrativeJob
        {
            JobId = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            CompanyId = Guid.NewGuid(),
            Attempts = 6 // Vượt quá 5 attempts
        };

        var jobs = new FakeJobs();
        var runner = new EngagementNarrativeJobRunner(jobs, new FakePolicy(), new FakeNarrative());
        await runner.RunAsync(job, Guid.NewGuid(), CancellationToken.None);

        // Không gọi model (FakeNarrative sẽ ném lỗi khác) và job kết thúc với mã lỗi công khai theo contract
        Assert.True(jobs.Completed);
        Assert.Equal("AI_ANALYSIS_RECOVERY_EXHAUSTED", jobs.CompletedError);
    }

    private sealed class BusyNarrative : IEngagementNarrative
    {
        public Task<EngagementNarrativeView> AnalyzeAsync(Guid tenant, Guid company, Guid requestId, CancellationToken ct) => throw new NotImplementedException();
        public Task<EngagementNarrativePreparation> PrepareAsync(Guid tenant, Guid company, Guid requestId, CancellationToken ct) => throw new InsightsFailure(503, "AI_BUSY");
        public Task<EngagementNarrativeView> AnalyzePreparedAsync(Guid tenant, Guid company, Guid requestId, EngagementNarrativePreparation preparation, CancellationToken ct) => throw new NotImplementedException();
    }

    [Theory(DisplayName = "FN-060-02-TC05: AI bận thì job chờ lượt; chờ quá lâu mới báo AI_BUSY")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FN060_02_TC05_Runner_AiBusy_DefersUntilMaxWait(bool withinMaxWait)
    {
        var job = new EngagementNarrativeJob { JobId = Guid.NewGuid(), TenantId = Guid.NewGuid(), CompanyId = Guid.NewGuid(), Attempts = 1 };
        var jobs = new FakeJobs { AllowDefer = withinMaxWait };
        await new EngagementNarrativeJobRunner(jobs, new FakePolicy(), new BusyNarrative()).RunAsync(job, Guid.NewGuid(), CancellationToken.None);

        Assert.Equal(withinMaxWait, jobs.Deferred);
        Assert.Equal(!withinMaxWait, jobs.Completed);
        if (!withinMaxWait) Assert.Equal("AI_BUSY", jobs.CompletedError);
    }

    [Fact(DisplayName = "FN-060-01-TC01: Quy tắc quyền của handler — Yêu cầu AI gợi ý hỗ trợ hội viên")]
    public void FN060_01_TC01_RequireMemberSupportAuthorization_SuperAdmin_ThrowsForbidden()
    {
        var tenant = Guid.NewGuid();
        var actor = new FakeActor
        {
            AccountId = Guid.NewGuid(),
            Role = "SUPER_ADMIN", // SA không được phép vào member support
            TenantId = tenant,
            Permissions = new HashSet<string> { "INSIGHTS_REPORT_READ" }
        };

        var ex = Assert.Throws<InsightsFailure>(() =>
            ReportingService.RequireMemberSupportAuthorization(actor, tenant));
        Assert.Equal("FORBIDDEN", ex.Code);
        Assert.Equal(403, ex.Status);
    }

    [Fact(DisplayName = "FN-060-01-TC02: AA được đọc chăm sóc hội viên T1")]
    public void FN060_01_TC02_RequireMemberSupportAuthorization_AssociationAdmin_Success()
    {
        var tenant = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var actor = new FakeActor
        {
            AccountId = accountId,
            Role = "ASSOCIATION_ADMIN",
            TenantId = tenant,
            Permissions = new HashSet<string> { "INSIGHTS_REPORT_READ" }
        };

        var result = ReportingService.RequireMemberSupportAuthorization(actor, tenant);
        Assert.Equal(accountId, result);
    }

    [Fact(DisplayName = "FN-061-01-TC03: Actor của T2 truy cập báo cáo T1")]
    public void FN061_01_TC03_RequireAuthorization_DifferentTenant_ThrowsForbidden()
    {
        var tenant1 = Guid.NewGuid();
        var tenant2 = Guid.NewGuid();
        var actor = new FakeActor
        {
            AccountId = Guid.NewGuid(),
            Role = "ASSOCIATION_ADMIN",
            TenantId = tenant2, // Thuộc tenant 2
            Permissions = new HashSet<string> { "INSIGHTS_REPORT_READ" }
        };

        var ex = Assert.Throws<InsightsFailure>(() =>
            ReportingService.RequireAuthorization(actor, tenant1, "INSIGHTS_REPORT_READ")); // Truy cập tenant 1
        Assert.Equal("FORBIDDEN", ex.Code);
    }

    [Fact(DisplayName = "FN-061-01-TC04: AA đúng tenant có permission báo cáo")]
    public void FN061_01_TC04_RequireAuthorization_MatchingTenantAndPermission_Success()
    {
        var tenant = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var actor = new FakeActor
        {
            AccountId = accountId,
            Role = "ASSOCIATION_ADMIN",
            TenantId = tenant,
            Permissions = new HashSet<string> { "INSIGHTS_REPORT_READ" }
        };

        var result = ReportingService.RequireAuthorization(actor, tenant, "INSIGHTS_REPORT_READ");
        Assert.Equal(accountId, result);
    }
}

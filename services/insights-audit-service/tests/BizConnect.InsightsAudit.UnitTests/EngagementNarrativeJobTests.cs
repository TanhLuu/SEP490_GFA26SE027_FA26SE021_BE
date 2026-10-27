using BizConnect.InsightsAudit.Application;
using BizConnect.InsightsAudit.Domain;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests;

public sealed class EngagementNarrativeJobTests
{
    private sealed record Actor(Guid? AccountId, Guid? TenantId, string? Role, IReadOnlySet<string> Permissions) : ICurrentActor;
    public sealed class Jobs : IEngagementNarrativeJobs
    {
        public int Queues, Reads, Completions, Preparations;
        public bool OwnLease = true;
        public Guid? Actor, Tenant, RequestId, Company;
        public EngagementNarrativeView? Result;
        public string? Error;
        public EngagementNarrativePreparation? Prepared;
        public EngagementNarrativeJobView? Stored;
        public Task<EngagementNarrativeJobView> QueueAsync(Guid tenant, Guid company, Guid actor, Guid requestId, CancellationToken ct, EngagementNarrativePreparation? preparation = null)
        { Prepared=preparation; Queues++; Tenant=tenant; Company=company; Actor=actor; RequestId=requestId; return Task.FromResult(Stored ?? new EngagementNarrativeJobView(Guid.NewGuid(),tenant,company,BizConnect.InsightsAudit.Domain.EngagementJobStatus.QUEUED,DateTimeOffset.UtcNow,null,null,2,null,null)); }
        public Task<EngagementNarrativeJobView?> GetAsync(Guid tenant, Guid actor, Guid jobId, CancellationToken ct)
        { Reads++; Tenant=tenant; Actor=actor; return Task.FromResult(Stored); }
        public Task<EngagementNarrativeJob?> ClaimAsync(Guid leaseToken, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> RenewAsync(Guid jobId, Guid leaseToken, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> PrepareAsync(Guid jobId, Guid leaseToken, EngagementNarrativePreparation preparation, CancellationToken ct)
        { Preparations++; Prepared=preparation; return Task.FromResult(OwnLease); }
        public Task CompleteAsync(Guid jobId, Guid leaseToken, EngagementNarrativeView? result, string? error, CancellationToken ct)
        { Completions++; Result=result; Error=error; return Task.CompletedTask; }
    }
    public sealed class Narrative : IEngagementNarrative
    {
        public int Preparations, Executions;
        public string Summary = "{\"score\":80}";
        public Guid? RequestId;
        public EngagementNarrativePreparation? Received;
        public Exception? Error;
        public EngagementNarrativeView View = new(Guid.NewGuid(), "HIGH", "Observed evidence only.", false);
        public Task<EngagementNarrativeView> AnalyzeAsync(Guid tenant, Guid company, Guid requestId, CancellationToken ct) => throw new InvalidOperationException("Synchronous path must never execute.");
        public Task<EngagementNarrativePreparation> PrepareAsync(Guid tenant, Guid company, Guid requestId, CancellationToken ct)
        { Preparations++; return Task.FromResult(new EngagementNarrativePreparation(Summary, new string('a',64), "HIGH")); }
        public Task<EngagementNarrativeView> AnalyzePreparedAsync(Guid tenant, Guid company, Guid requestId, EngagementNarrativePreparation preparation, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested(); Executions++; RequestId=requestId; Received=preparation;
            return Error is null ? Task.FromResult(View) : Task.FromException<EngagementNarrativeView>(Error);
        }
    }
    private sealed class Policy(string? denied = null) : IInsightsPackagePolicy
    {
        public List<string> Calls = [];
        public Task RequireAsync(Guid tenant, string code, CancellationToken ct)
        { Calls.Add(code); if(code==denied) throw new InsightsFailure(403,"PACKAGE_CAPABILITY_DISABLED"); return Task.CompletedTask; }
    }
    private static EngagementNarrativeJob Job() => new() { JobId=Guid.NewGuid(), TenantId=Guid.NewGuid(), CompanyId=Guid.NewGuid(), ClientRequestId=Guid.NewGuid() };

    [Fact]
    public void DatabaseChecksRequireLevelsExplicitlyInsteadOfAcceptingSqlUnknown()
    {
        // Generate DDL without opening a connection. PostgreSQL CHECK accepts UNKNOWN for NULL comparisons.
        using var db = new InsightsAuditDbContext(new DbContextOptionsBuilder<InsightsAuditDbContext>()
            .UseNpgsql("Host=unused.invalid;Database=unused;Username=unused").Options);
        var sql = db.Database.GenerateCreateScript();
        Assert.Contains("expected_level IS NOT NULL AND expected_level IN", sql);
        Assert.Contains("engagement_level IS NOT NULL AND engagement_level IN", sql);
    }

    [Fact]
    public async Task QueueValidatesActorAndSubjectBeforeLocalStorage()
    {
        var job=Job(); var store=new Jobs();
        var actor=new Actor(Guid.NewGuid(),job.TenantId,"ASSOCIATION_ADMIN",new HashSet<string>{"INSIGHTS_REPORT_READ"});
        var handler=new EngagementNarrativeJobHandler(actor,store,new Policy());
        await handler.Handle(new QueueEngagementNarrative(job.TenantId,job.CompanyId,job.ClientRequestId),default);
        Assert.Equal(actor.AccountId,store.Actor); Assert.Equal(job.TenantId,store.Tenant); Assert.Equal(job.CompanyId,store.Company); Assert.Equal(job.ClientRequestId,store.RequestId);
        await Assert.ThrowsAsync<InsightsFailure>(()=>handler.Handle(new QueueEngagementNarrative(Guid.NewGuid(),job.CompanyId,job.ClientRequestId),default));
        await Assert.ThrowsAsync<InsightsFailure>(()=>handler.Handle(new QueueEngagementNarrative(job.TenantId,Guid.Empty,job.ClientRequestId),default));
        Assert.Equal(1,store.Queues);
    }

    [Fact]
    public async Task QueuingNewWorkWakesIdleWorkersButReplayingAFinishedJobDoesNot()
    {
        var job=Job(); var store=new Jobs(); var wakeup=new EngagementNarrativeWakeup();
        var actor=new Actor(Guid.NewGuid(),job.TenantId,"ASSOCIATION_ADMIN",new HashSet<string>{"INSIGHTS_REPORT_READ"});
        var handler=new EngagementNarrativeJobHandler(actor,store,new Policy(),wakeup);
        var idle=wakeup.Next;
        await handler.Handle(new QueueEngagementNarrative(job.TenantId,job.CompanyId,job.ClientRequestId),default);
        Assert.True(idle.IsCompleted);
        var next=wakeup.Next; Assert.False(next.IsCompleted);
        store.Stored=new EngagementNarrativeJobView(job.JobId,job.TenantId,job.CompanyId,BizConnect.InsightsAudit.Domain.EngagementJobStatus.FAILED,DateTimeOffset.UtcNow,null,DateTimeOffset.UtcNow,0,null,"AI_PROVIDER_TIMEOUT");
        await handler.Handle(new QueueEngagementNarrative(job.TenantId,job.CompanyId,job.ClientRequestId),default);
        Assert.False(next.IsCompleted);
    }

    [Theory]
    [InlineData("BUSINESS_OWNER",true)]
    [InlineData("SUPER_ADMIN",true)]
    [InlineData("CUSTOM",false)]
    public async Task IneligibleActorsCannotQueueOrReadJobs(string role,bool permission)
    {
        var job=Job(); var store=new Jobs(); var actor=new Actor(Guid.NewGuid(),job.TenantId,role,new HashSet<string>(permission?["INSIGHTS_REPORT_READ"]:[]));
        var handler=new EngagementNarrativeJobHandler(actor,store,new Policy());
        Assert.Equal(403,(await Assert.ThrowsAsync<InsightsFailure>(()=>handler.Handle(new QueueEngagementNarrative(job.TenantId,job.CompanyId,job.ClientRequestId),default))).Status);
        Assert.Equal(403,(await Assert.ThrowsAsync<InsightsFailure>(()=>handler.Handle(new GetEngagementNarrativeJob(job.TenantId,job.JobId),default))).Status);
        Assert.Equal(0,store.Queues); Assert.Equal(0,store.Reads);
    }

    [Fact]
    public async Task ReadIsScopedToCurrentActorAndTenantAndDoesNotRevealAbsenceReason()
    {
        var job=Job(); var store=new Jobs(); var actor=new Actor(Guid.NewGuid(),job.TenantId,"CUSTOM",new HashSet<string>{"INSIGHTS_REPORT_READ"});
        var handler=new EngagementNarrativeJobHandler(actor,store,new Policy());
        Assert.Equal("AI_ANALYSIS_JOB_NOT_FOUND",(await Assert.ThrowsAsync<InsightsFailure>(()=>handler.Handle(new GetEngagementNarrativeJob(job.TenantId,job.JobId),default))).Code);
        Assert.Equal(actor.AccountId,store.Actor); Assert.Equal(job.TenantId,store.Tenant);
    }

    [Fact]
    public async Task WorkerFreezesFactsBeforeDeliveryAndUsesDurableJobId()
    {
        var job=Job(); var store=new Jobs(); var policy=new Policy(); var narrative=new Narrative();
        await new EngagementNarrativeJobRunner(store,policy,narrative).RunAsync(job,Guid.NewGuid(),default);
        Assert.Equal(["ADVANCED_ANALYTICS"],policy.Calls);
        Assert.Equal(1,store.Preparations); Assert.Equal(store.Prepared,narrative.Received);
        Assert.Equal(job.JobId,narrative.RequestId); Assert.NotEqual(job.ClientRequestId,narrative.RequestId);
        Assert.Equal(narrative.View,store.Result); Assert.Null(store.Error);
    }

    [Fact]
    public async Task RecoveredLeaseReusesExactPreparedBodyInsteadOfRecalculatingChangingFacts()
    {
        var job=Job(); job.PreparedSummaryJson="{\"score\":70}"; job.SubjectVersion=new string('b',64); job.ExpectedLevel="HIGH";
        var store=new Jobs(); var narrative=new Narrative();
        await new EngagementNarrativeJobRunner(store,new Policy(),narrative).RunAsync(job,Guid.NewGuid(),default);
        Assert.Equal(0,narrative.Preparations); Assert.Equal(0,store.Preparations);
        Assert.Equal(job.PreparedSummaryJson,narrative.Received!.InteractionSummaryJson); Assert.Equal(job.SubjectVersion,narrative.Received.SubjectVersion);
        Assert.Equal(job.JobId,narrative.RequestId);
    }

    [Theory]
    [InlineData("ADVANCED_ANALYTICS")]
    public async Task RevokedPackageNeverPreparesFactsOrExecutesProvider(string denied)
    {
        var store=new Jobs(); var narrative=new Narrative();
        await new EngagementNarrativeJobRunner(store,new Policy(denied),narrative).RunAsync(Job(),Guid.NewGuid(),default);
        Assert.Equal(0,narrative.Preparations); Assert.Equal(0,narrative.Executions); Assert.Equal("PACKAGE_CAPABILITY_DISABLED",store.Error);
    }

    [Fact]
    public async Task LostPreparationLeaseNeverInvokesAiOrCompletesAnotherWorkersJob()
    {
        var store=new Jobs{OwnLease=false}; var narrative=new Narrative();
        await new EngagementNarrativeJobRunner(store,new Policy(),narrative).RunAsync(Job(),Guid.NewGuid(),default);
        Assert.Equal(0,narrative.Executions); Assert.Equal(0,store.Completions);
    }

    [Theory]
    [InlineData("AI_PROVIDER_TIMEOUT","AI_PROVIDER_TIMEOUT")]
    [InlineData("AI_ANALYSIS_LIMIT_REACHED","AI_ANALYSIS_LIMIT_REACHED")]
    [InlineData("sensitive provider exception with token","AI_DEPENDENCY_UNAVAILABLE")]
    public async Task WorkerPersistsOnlyAllowlistedErrorCodes(string failure,string expected)
    {
        var store=new Jobs(); var narrative=new Narrative{Error=new InsightsFailure(503,failure)};
        await new EngagementNarrativeJobRunner(store,new Policy(),narrative).RunAsync(Job(),Guid.NewGuid(),default);
        Assert.Null(store.Result); Assert.Equal(expected,store.Error);
    }

    [Theory]
    [InlineData("AI_ENGAGEMENT_INVALID_RESPONSE")]
    [InlineData("AI_PROVIDER_TIMEOUT")]
    [InlineData("AI_ANALYSIS_LIMIT_REACHED")]
    [InlineData("AI_ENTITLEMENT_DENIED")]
    public async Task ModelFailureNeverMasqueradesAsAiAdvice(string failure)
    {
        var store=new Jobs();
        var narrative=new Narrative{Error=new InsightsFailure(502,failure), Summary="{\"evidence\":\"Rule summary\"}"};
        await new EngagementNarrativeJobRunner(store,new Policy(),narrative).RunAsync(Job(),Guid.NewGuid(),default);
        Assert.Null(store.Result); Assert.Equal(failure,store.Error);
    }

    [Fact]
    public async Task ShutdownCancellationDoesNotInventTerminalFailure()
    {
        var store=new Jobs(); var narrative=new Narrative(); using var stop=new CancellationTokenSource(); stop.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>new EngagementNarrativeJobRunner(store,new Policy(),narrative).RunAsync(Job(),Guid.NewGuid(),stop.Token));
        Assert.Equal(0,store.Completions);
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CompletedResultRechecksCurrentPackageOnBothQueueReplayAndRead(bool replay)
    {
        var job=Job(); var actor=new Actor(Guid.NewGuid(),job.TenantId,"ASSOCIATION_ADMIN",new HashSet<string>{"INSIGHTS_REPORT_READ"});
        var store=new Jobs{Stored=new(job.JobId,job.TenantId,job.CompanyId,BizConnect.InsightsAudit.Domain.EngagementJobStatus.SUCCEEDED,DateTimeOffset.UtcNow,null,DateTimeOffset.UtcNow,0,new(Guid.NewGuid(),"HIGH","Stored result",false),null)};
        var policy=new Policy("ADVANCED_ANALYTICS"); var handler=new EngagementNarrativeJobHandler(actor,store,policy);
        var error=replay
            ? await Assert.ThrowsAsync<InsightsFailure>(()=>handler.Handle(new QueueEngagementNarrative(job.TenantId,job.CompanyId,job.ClientRequestId),default))
            : await Assert.ThrowsAsync<InsightsFailure>(()=>handler.Handle(new GetEngagementNarrativeJob(job.TenantId,job.JobId),default));
        Assert.Equal("PACKAGE_CAPABILITY_DISABLED",error.Code);
        Assert.Equal(["ADVANCED_ANALYTICS"],policy.Calls);
    }

    [Theory]
    [InlineData(BizConnect.InsightsAudit.Domain.EngagementJobStatus.QUEUED)]
    [InlineData(BizConnect.InsightsAudit.Domain.EngagementJobStatus.RUNNING)]
    [InlineData(BizConnect.InsightsAudit.Domain.EngagementJobStatus.FAILED)]
    public async Task NonResultStatusNeverWaitsForUnavailablePackageService(BizConnect.InsightsAudit.Domain.EngagementJobStatus status)
    {
        var job=Job(); var actor=new Actor(Guid.NewGuid(),job.TenantId,"ASSOCIATION_ADMIN",new HashSet<string>{"INSIGHTS_REPORT_READ"});
        var store=new Jobs{Stored=new(job.JobId,job.TenantId,job.CompanyId,status,DateTimeOffset.UtcNow,null,null,2,null,null)};
        var policy=new Policy("ADVANCED_ANALYTICS"); var handler=new EngagementNarrativeJobHandler(actor,store,policy);
        Assert.Equal(status,(await handler.Handle(new GetEngagementNarrativeJob(job.TenantId,job.JobId),default)).Status);
        Assert.Empty(policy.Calls);
    }

    [Fact]
    public async Task RevokedFinancialPermissionBlocksReadingPreparedFinancialAdvice()
    {
        var job=Job();var actor=new Actor(Guid.NewGuid(),job.TenantId,"CUSTOM",new HashSet<string>{"INSIGHTS_REPORT_READ"});
        var store=new Jobs{Stored=new(job.JobId,job.TenantId,job.CompanyId,BizConnect.InsightsAudit.Domain.EngagementJobStatus.SUCCEEDED,DateTimeOffset.UtcNow,null,DateTimeOffset.UtcNow,0,new(Guid.NewGuid(),"HIGH","Private financial advice",false),null,true)};
        var handler=new EngagementNarrativeJobHandler(actor,store,new Policy());
        Assert.Equal(403,(await Assert.ThrowsAsync<InsightsFailure>(()=>handler.Handle(new GetEngagementNarrativeJob(job.TenantId,job.JobId),default))).Status);
    }

    [Fact]
    public async Task RepeatedCrashRecoveryIsBoundedWithoutCallingProvider()
    {
        var job=Job(); job.Attempts=6; var store=new Jobs(); var narrative=new Narrative();
        await new EngagementNarrativeJobRunner(store,new Policy(),narrative).RunAsync(job,Guid.NewGuid(),default);
        Assert.Equal("AI_ANALYSIS_RECOVERY_EXHAUSTED",store.Error); Assert.Equal(0,narrative.Executions);
    }

}

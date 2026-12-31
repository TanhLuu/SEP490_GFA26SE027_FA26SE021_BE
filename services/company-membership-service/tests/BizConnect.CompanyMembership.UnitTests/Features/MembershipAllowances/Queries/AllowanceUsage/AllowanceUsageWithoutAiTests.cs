using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.AiAssistant;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
using BizConnect.CompanyMembership.Domain.Rules;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipAllowances.Queries.AllowanceUsage;

/// <summary>A member's benefits stay readable while the AI service is down; only the question length is unknown.</summary>
public sealed class AllowanceUsageWithoutAiTests
{
    private readonly MembershipAllowanceWorld _w = new();

    private sealed class Limits(Func<CancellationToken, Task<int>> answer) : IAiAssistantClient
    {
        public Task<int> MaxQuestionCharsAsync(Guid tenant, CancellationToken ct) => answer(ct);
        public Task<object> SendAsync(AiAssistantOperation operation, Guid tenant, Guid actor, Guid? conversation, AiAssistantInput? input,
            CancellationToken ct, AiAnswerDeltaSink? onDelta = null, AiReadingProgressSink? onProgress = null) => throw new NotSupportedException();
    }

    private Task<MembershipAllowancesView> Read(Func<CancellationToken, Task<int>> answer, CancellationToken ct = default)
    {
        _w.Seed();
        return new MembershipAllowanceActions(_w.Store, _w.Actor, _w.Clock, _w.Tenants, _w.Quota, new Limits(answer))
            .AllowanceReadUsageAsync(TestData.TenantId, TestData.CompanyId, ct);
    }

    private static void HasEveryBenefit(MembershipAllowancesView view)
    {
        Assert.Equal(PackageAllowances.Rules.Select(x => x.FieldName), view.Allowances.Select(x => x.FieldName));
        Assert.Equal(10, view.Allowances.Single(x => x.FieldName == "aiQuestionsPerMonth").Limit);
    }

    [Fact]
    public async Task AnsweringAiGivesTheQuestionLength()
    {
        var view = await Read(_ => Task.FromResult(800));

        HasEveryBenefit(view);
        Assert.Equal(800, view.MaxQuestionChars);
    }

    [Theory]
    [InlineData(503, "AI_CONFIGURATION_INVALID")]
    [InlineData(503, "AI_SYNC_NOT_CONFIGURED")]
    [InlineData(429, "AI_RATE_LIMITED")]
    public async Task FailingAiLeavesOnlyTheQuestionLengthUnknown(int status, string code)
    {
        var view = await Read(_ => throw new BusinessException(status, code));

        HasEveryBenefit(view);
        Assert.Null(view.MaxQuestionChars);
    }

    [Fact]
    public async Task SilentAiIsNotWaitedForLong()
    {
        var view = await Read(async ct => { await Task.Delay(Timeout.Infinite, ct); return 0; }).WaitAsync(TimeSpan.FromSeconds(20));

        HasEveryBenefit(view);
        Assert.Null(view.MaxQuestionChars);
    }

    [Fact]
    public async Task CallerCancellationIsStillACancellation()
    {
        using var caller = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Read(async ct =>
        {
            caller.Cancel();
            await Task.Delay(Timeout.Infinite, ct);
            return 0;
        }, caller.Token));
    }
}

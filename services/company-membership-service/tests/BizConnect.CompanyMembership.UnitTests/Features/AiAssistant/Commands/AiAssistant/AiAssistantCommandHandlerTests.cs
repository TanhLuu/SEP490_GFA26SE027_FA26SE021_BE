using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.AiAssistant;
using BizConnect.CompanyMembership.Application.Features.AiAssistant.Commands.AiAssistant;

namespace BizConnect.CompanyMembership.UnitTests.Features.AiAssistant.Commands.AiAssistant;

/// <summary>
/// An active member question consumes one AI allowance. Failures refund it, successful replays do not charge again and an oversized question is rejected before reservation.
/// </summary>
[Trait("Scope", "Core")]
public sealed class AiAssistantCommandHandlerTests
{
    private readonly FakeCompanyStore _store = new();
    private readonly TestActor _actor = new();
    private readonly TestClock _clock = new();
    private readonly FakePlatformQuota _quota = new();
    private readonly FakeAssistant _client = new();
    private readonly Guid _conversation = Guid.NewGuid();
    private readonly Guid _request = Guid.NewGuid();
    private MembershipAllowanceActions Benefits() => new(_store, _actor, _clock, new FakeTenantValidation(), _quota);
    private void Seed() { TestData.ApprovedBusiness(_store); TestData.Member(_store); }

    private Task<object> Execute(string text = "How can I renew?") =>
        new AiAssistantCommandHandler(_actor, _store, _client, _clock, Benefits()).Handle(new(AiAssistantOperation.Answer, TestData.TenantId, TestData.CompanyId, _conversation, new(text, _request)), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task AnswersForAuthorizedActorWithOneQuestionCharge()
    {
        Seed();

        var result = await Execute();

        Assert.Same(_client.Result, result);
        var call = Assert.Single(_client.Calls);

        Assert.Equal((TestData.TenantId, TestData.AccountId), (call.Tenant, call.Actor));
        Assert.Equal(1, _store.Rows<MembershipAllowanceUsage>().Sum(u => u.Quantity));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task FailedAnswerCompensatesQuestionCharge()
    {
        Seed();
        _client.Failure = new BusinessException(503, "AI_UNAVAILABLE");

        await Assert.ThrowsAsync<BusinessException>(() => Execute());
        Assert.Equal(0, _store.Rows<MembershipAllowanceUsage>().Sum(u => u.Quantity));
        Assert.Equal(2, _store.Rows<MembershipAllowanceUsage>().Count());
        Assert.Single(_client.Calls);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task FailedReplayCannotRefundPreviouslySuccessfulAnswer()
    {
        Seed();

        await Execute();
        _client.Failure = new BusinessException(503, "AI_UNAVAILABLE");

        await Assert.ThrowsAsync<BusinessException>(() => Execute());
        Assert.Equal(1, _store.Rows<MembershipAllowanceUsage>().Sum(u => u.Quantity));
        Assert.Single(_store.Rows<MembershipAllowanceUsage>());
        Assert.Equal(2, _client.Calls.Count);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task NoEvidenceAndItsReplayLeaveTheQuestionBalanceIntact()
    {
        Seed();
        var answer = new AiAnswerView(Guid.NewGuid(), "SUCCEEDED", "No evidence", false, 0, NoEvidence: true);
        _client.Result = answer;
        await Execute();
        _client.Result = answer with { Duplicate = true };
        await Execute();

        Assert.Equal(0, _store.Rows<MembershipAllowanceUsage>().Sum(u => u.Quantity));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task NonMemberCannotAsk()
    {
        TestData.ApprovedBusiness(_store);

        await Expect.Failure(() => Execute(), "ACTIVE_MEMBERSHIP_REQUIRED", 403);
        Assert.Empty(_client.Calls);
        Assert.Empty(_store.Rows<MembershipAllowanceUsage>());
    }
}

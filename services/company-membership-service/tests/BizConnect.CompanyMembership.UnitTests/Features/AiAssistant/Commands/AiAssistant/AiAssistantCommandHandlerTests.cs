using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.AiAssistant;
using BizConnect.CompanyMembership.Application.Features.AiAssistant.Commands.AiAssistant;

namespace BizConnect.CompanyMembership.UnitTests.Features.AiAssistant.Commands.AiAssistant;

public sealed class AiAssistantCommandHandlerTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private readonly TestClock _clock=new();
    private readonly FakePlatformQuota _quota=new();
    private readonly FakeAssistant _client=new();
    private readonly Guid _conversation=Guid.NewGuid();
    private readonly Guid _request=Guid.NewGuid();
    private MembershipAllowanceActions Benefits() => new(_store,_actor,_clock,new FakeTenantValidation(),_quota);
    private void Seed() { TestData.ApprovedBusiness(_store); TestData.Member(_store); }

    private Task<object> Execute(string text = "How can I renew?") =>
        new AiAssistantCommandHandler(_actor, _store, _client, _clock, Benefits()).Handle(new(AiAssistantOperation.Answer, TestData.TenantId, TestData.CompanyId, _conversation, new(text, _request)), default);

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

    [Fact]
    public async Task RetryAfterTimeoutAndSuccessfulReplayChargeOnlyOnce()
    {
        Seed();
        _client.Failure = new TimeoutException();
        await Assert.ThrowsAsync<TimeoutException>(() => Execute());
        _client.Failure = null;
        _client.Result = new AiAnswerView(Guid.NewGuid(), "SUCCEEDED", "Saved answer", true, 1);

        await Execute();
        await Execute();

        Assert.Equal(1, _store.Rows<MembershipAllowanceUsage>().Sum(u => u.Quantity));
    }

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

    [Fact]
    public async Task OversizedQuestionIsRejectedBeforeReservation()
    {
        Seed();
        _client.MaximumCharacters = 10;

        var error = await Assert.ThrowsAsync<BusinessException>(() => Execute(new string ('a', 11)));

        Assert.Equal((422, "AI_QUESTION_TOO_LONG", 10), (error.Status, error.Code, error.MaxQuestionChars));
        Assert.Empty(_store.Rows<MembershipAllowanceUsage>());
        Assert.Empty(_client.Calls);
    }
}

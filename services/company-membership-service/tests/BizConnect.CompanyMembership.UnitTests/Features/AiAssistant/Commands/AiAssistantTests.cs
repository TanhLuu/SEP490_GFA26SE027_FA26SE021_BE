using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.AiAssistant;
using BizConnect.CompanyMembership.Application.Features.AiAssistant.Commands.AiAssistant;

namespace BizConnect.CompanyMembership.UnitTests.Features.AiAssistant.Commands;

// FN-063-01 Create conversation and send assistant question
public sealed class AiAssistantTests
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

    [Fact, UnitCase("FN-063-01", "UTCID02", "N", Pre = "Owner of an active member company with question allowance", Input = "Ask the association assistant",
        Return = "AI answer returned; request scoped to tenant, account and company; one question charged", Exception = "None")]
    public async Task FN063_01_UTCID02_AnswersWithTrustedOwnerScopeAndOneQuestionCharge()
    {
        Seed();

        var result = await Execute();

        Assert.Same(_client.Result, result);
        var call = Assert.Single(_client.Calls);

        Assert.Equal((TestData.TenantId, TestData.AccountId, TestData.CompanyId), (call.Tenant, call.Actor, call.Scope!.CompanyId));
        Assert.Equal(1, _store.Rows<MembershipAllowanceUsage>().Sum(u => u.Quantity));
    }

    [Fact, UnitCase("FN-063-01", "UTCID06", "A", Pre = "Question reserved; AI service fails", Input = "Ask the association assistant",
        Return = "Reservation released by a compensating entry (net usage 0)", Exception = "BusinessException 503 AI_UNAVAILABLE")]
    public async Task FN063_01_UTCID06_FailedAnswerCompensatesQuestionCharge()
    {
        Seed();
        _client.Failure = new BusinessException(503, "AI_UNAVAILABLE");

        await Assert.ThrowsAsync<BusinessException>(() => Execute());
        Assert.Equal(0, _store.Rows<MembershipAllowanceUsage>().Sum(u => u.Quantity));
        Assert.Equal(2, _store.Rows<MembershipAllowanceUsage>().Count());
        Assert.Single(_client.Calls);
    }

    [Fact, UnitCase("FN-063-01", "UTCID07", "A", Pre = "Same client request succeeded previously", Input = "Replay then AI transport failure",
        Return = "Original successful charge retained", Exception = "BusinessException:503")]
    public async Task FN063_01_UTCID07_FailedReplayCannotRefundPreviouslySuccessfulAnswer()
    {
        Seed();

        await Execute();
        _client.Failure = new BusinessException(503, "AI_UNAVAILABLE");

        await Assert.ThrowsAsync<BusinessException>(() => Execute());
        Assert.Equal(1, _store.Rows<MembershipAllowanceUsage>().Sum(u => u.Quantity));
        Assert.Single(_store.Rows<MembershipAllowanceUsage>());
        Assert.Equal(2, _client.Calls.Count);
    }

    [Fact, UnitCase("FN-063-01", "UTCID12", "B", Pre = "Maximum question length 10", Input = "11 characters",
        Return = "No reservation or AI answer call", Exception = "BusinessException:422")]
    public async Task FN063_01_UTCID12_OversizedQuestionIsRejectedBeforeReservation()
    {
        Seed();
        _client.MaximumCharacters = 10;

        var error = await Assert.ThrowsAsync<BusinessException>(() => Execute(new string ('a', 11)));

        Assert.Equal((422, "AI_QUESTION_TOO_LONG", 10), (error.Status, error.Code, error.MaxQuestionChars));
        Assert.Empty(_store.Rows<MembershipAllowanceUsage>());
        Assert.Empty(_client.Calls);
    }

    [Fact, UnitCase("FN-063-01", "UTCID08", "A", Pre = "Caller owns another company", Input = "Ask the assistant for this company",
        Return = "No AI request; no allowance used", Exception = "BusinessException 403")]
    public async Task FN063_01_UTCID08_OtherOwnerCannotAskForCompany()
    {
        Seed();
        _actor.Company = Guid.NewGuid();

        var error = await Assert.ThrowsAsync<BusinessException>(() => Execute());

        Assert.Equal(403, error.Status);
        Assert.Empty(_client.Calls);
        Assert.Empty(_store.Rows<MembershipAllowanceUsage>());
    }
}

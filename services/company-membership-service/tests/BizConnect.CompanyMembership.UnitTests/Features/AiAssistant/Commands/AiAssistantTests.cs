using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.AiAssistant;
using BizConnect.CompanyMembership.Application.Features.AiAssistant.Commands.AiAssistant;

namespace BizConnect.CompanyMembership.UnitTests.Features.AiAssistant.Commands;

// FN-031-06 Ask association AI assistant and resolve requesting account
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

    [Fact, UnitCase("FN-031-06", "UTCID01", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN031_06_UTCID01_AnswersWithTrustedOwnerScopeAndOneQuestionCharge()
    {
        Seed();

        var result = await Execute();

        Assert.Same(_client.Result, result);
        var call = Assert.Single(_client.Calls);

        Assert.Equal((TestData.TenantId, TestData.AccountId, TestData.CompanyId), (call.Tenant, call.Actor, call.Scope!.CompanyId));
        Assert.Equal(1, _store.Rows<MembershipAllowanceUsage>().Sum(u => u.Quantity));
    }

    [Fact, UnitCase("FN-031-06", "UTCID02", "A", Pre = "AI request fails after reserving a question", Input = "Valid request",
        Return = "One compensating release", Exception = "BusinessException:503")]
    public async Task FN031_06_UTCID02_FailedAnswerCompensatesQuestionCharge()
    {
        Seed();
        _client.Failure = new BusinessException(503, "AI_UNAVAILABLE");

        await Assert.ThrowsAsync<BusinessException>(() => Execute());
        Assert.Equal(0, _store.Rows<MembershipAllowanceUsage>().Sum(u => u.Quantity));
        Assert.Equal(2, _store.Rows<MembershipAllowanceUsage>().Count());
        Assert.Single(_client.Calls);
    }

    [Fact, UnitCase("FN-031-06", "UTCID03", "A", Pre = "Same client request succeeded previously", Input = "Replay then AI transport failure",
        Return = "Original successful charge retained", Exception = "BusinessException:503")]
    public async Task FN031_06_UTCID03_FailedReplayCannotRefundPreviouslySuccessfulAnswer()
    {
        Seed();

        await Execute();
        _client.Failure = new BusinessException(503, "AI_UNAVAILABLE");

        await Assert.ThrowsAsync<BusinessException>(() => Execute());
        Assert.Equal(1, _store.Rows<MembershipAllowanceUsage>().Sum(u => u.Quantity));
        Assert.Single(_store.Rows<MembershipAllowanceUsage>());
        Assert.Equal(2, _client.Calls.Count);
    }

    [Fact, UnitCase("FN-031-06", "UTCID04", "N", Pre = "AI finds no supporting evidence", Input = "Valid request",
        Return = "Question reservation compensated", Exception = "None")]
    public async Task FN031_06_UTCID04_NoEvidenceAnswerDoesNotCostQuestion()
    {
        Seed();
        _client.Result = new AiAnswerView(Guid.NewGuid(), "SUCCEEDED", "No evidence", false, 0, NoEvidence: true);

        await Execute();

        Assert.Equal(0, _store.Rows<MembershipAllowanceUsage>().Sum(u => u.Quantity));
        Assert.Equal(2, _store.Rows<MembershipAllowanceUsage>().Count());
    }

    [Fact, UnitCase("FN-031-06", "UTCID05", "B", Pre = "Maximum question length 10", Input = "11 characters",
        Return = "No reservation or AI answer call", Exception = "BusinessException:422")]
    public async Task FN031_06_UTCID05_OversizedQuestionIsRejectedBeforeReservation()
    {
        Seed();
        _client.MaximumCharacters = 10;

        var error = await Assert.ThrowsAsync<BusinessException>(() => Execute(new string ('a', 11)));

        Assert.Equal((422, "AI_QUESTION_TOO_LONG", 10), (error.Status, error.Code, error.MaxQuestionChars));
        Assert.Empty(_store.Rows<MembershipAllowanceUsage>());
        Assert.Empty(_client.Calls);
    }

    [Fact, UnitCase("FN-031-06", "UTCID06", "A", Pre = "Caller owns another company", Input = "Valid request",
        Return = "No AI request or quota use", Exception = "BusinessException:403")]
    public async Task FN031_06_UTCID06_OtherOwnerCannotAskForCompany()
    {
        Seed();
        _actor.Company = Guid.NewGuid();

        var error = await Assert.ThrowsAsync<BusinessException>(() => Execute());

        Assert.Equal(403, error.Status);
        Assert.Empty(_client.Calls);
        Assert.Empty(_store.Rows<MembershipAllowanceUsage>());
    }
}

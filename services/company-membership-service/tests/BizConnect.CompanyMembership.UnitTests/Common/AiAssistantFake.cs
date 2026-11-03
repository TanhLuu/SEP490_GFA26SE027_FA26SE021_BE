using BizConnect.CompanyMembership.Application.Features.AiAssistant;
namespace BizConnect.CompanyMembership.UnitTests.Common;
public sealed class FakeAssistant : IAiAssistantClient
{
    public int MaximumCharacters { get; set; } = 1000;
    public object Result { get; set; } = new AiAnswerView(Guid.NewGuid(),"SUCCEEDED","Verified answer",false,1);
    public Exception? Failure { get; set; }
    public List<(AiAssistantOperation Operation,Guid Tenant,Guid Actor,Guid? Conversation,AiAssistantInput? Input,AiAssistantOwnerScope? Scope)> Calls { get; } = [];
    public Task<int> MaxQuestionCharsAsync(Guid tenant,CancellationToken ct) => Task.FromResult(MaximumCharacters);
    public Task<object> SendAsync(AiAssistantOperation operation,Guid tenant,Guid actor,Guid? conversation,AiAssistantInput? input,CancellationToken ct,AiAnswerDeltaSink? delta=null,AiAssistantOwnerScope? ownerScope=null) { Calls.Add((operation,tenant,actor,conversation,input,ownerScope)); if(Failure is not null) throw Failure; return Task.FromResult(Result); }
}

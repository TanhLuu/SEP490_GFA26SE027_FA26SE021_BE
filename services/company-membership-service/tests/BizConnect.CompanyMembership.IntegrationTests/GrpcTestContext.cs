using System.Reflection;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Http;
namespace Reconciliation;
internal sealed class Call : ServerCallContext
{
    public Call(HttpContext? http=null) { UserState["__HttpContext"]=http ?? new DefaultHttpContext(); }
    public Metadata Headers { get; } = new();
    protected override string MethodCore=>"test"; protected override string HostCore=>"localhost"; protected override string PeerCore=>"test";
    protected override DateTime DeadlineCore=>DateTime.UtcNow.AddSeconds(5);
    protected override Metadata RequestHeadersCore=>Headers;
    protected override CancellationToken CancellationTokenCore=>default;
    protected override Metadata ResponseTrailersCore {get;}=new();
    protected override Status StatusCore {get;set;}
    protected override WriteOptions? WriteOptionsCore {get;set;}
    protected override AuthContext AuthContextCore=>new("test",new Dictionary<string,List<AuthProperty>>());
    protected override ContextPropagationToken CreatePropagationTokenCore(ContextPropagationOptions? options)=>throw new NotSupportedException();
    protected override Task WriteResponseHeadersAsyncCore(Metadata headers)=>Task.CompletedTask;
}
public class Sender : DispatchProxy
{
    public Func<object,object> Reply {get;set;}=null!;
    public static IMediator Create(Func<object,object> reply)
    { var instance=Create<IMediator,Sender>();((Sender)(object)instance).Reply=reply;return instance; }
    protected override object? Invoke(MethodInfo? method,object?[]? args)
    {
        var result=Reply(args![0]!);
        return typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(method!.ReturnType.GetGenericArguments()[0]).Invoke(null,[result]);
    }
}

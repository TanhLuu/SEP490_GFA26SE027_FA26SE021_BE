using System.Net;
using System.Net.Http.Json;
using Google.Protobuf;
using Grpc.Core;
using Xunit;
namespace Reconciliation;
internal sealed class Wire(Func<HttpRequestMessage,Task<HttpResponseMessage>> reply) : HttpMessageHandler
{
    public List<string> Paths { get; } = [];
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
    { Paths.Add(request.RequestUri!.AbsolutePath); return reply(request); }
    public static HttpResponseMessage Rpc(IMessage? message=null,StatusCode code=StatusCode.OK)
    {
        var payload=message?.ToByteArray() ?? [];
        var bytes=new byte[payload.Length+5]; System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(1,4),payload.Length);payload.CopyTo(bytes,5);
        var response=new HttpResponseMessage(HttpStatusCode.OK){Version=HttpVersion.Version20,Content=new ByteArrayContent(message is null ? [] : bytes)};
        response.Content.Headers.ContentType=new("application/grpc");response.TrailingHeaders.Add("grpc-status",((int)code).ToString());return response;
    }
}

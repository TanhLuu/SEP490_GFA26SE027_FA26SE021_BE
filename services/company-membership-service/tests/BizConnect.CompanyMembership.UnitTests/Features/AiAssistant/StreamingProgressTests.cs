using System.Net;
using System.Reflection;
using System.Text;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.AiAssistant;
using BizConnect.CompanyMembership.Infrastructure.External;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.AiAssistant;

public sealed class StreamingProgressTests
{
    private static Task<byte[]> Relay(string events, AiReadingProgressSink progress, AiAnswerDeltaSink delta)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(events) };
        var method = typeof(AiAssistantClient).GetMethod("RelayAsync", BindingFlags.NonPublic | BindingFlags.Static)!;
        return (Task<byte[]>)method.Invoke(null, [response, delta, progress, CancellationToken.None])!;
    }

    [Fact]
    public async Task ProgressCanPrecedeDoneButTextWaitsForFinalAuthorization()
    {
        var progress = new List<AiReadingProgress>();
        var deltas = new List<string>();
        var result = await Relay("event: progress\ndata: {\"stage\":\"READING\",\"completed\":1,\"total\":2}\n\n"
            + "event: delta\ndata: {\"text\":\"Unpublished answer\"}\n\n"
            + "event: done\ndata: {\"status\":\"SUCCEEDED\"}\n\n",
            (value, _) => { progress.Add(value); return Task.CompletedTask; },
            (text, _) => { deltas.Add(text); return Task.CompletedTask; });
        Assert.Equal("READING", Assert.Single(progress).Stage);
        Assert.Empty(deltas);
        Assert.Contains("SUCCEEDED", Encoding.UTF8.GetString(result));
    }

    [Theory]
    [InlineData("ACCOUNT", 0, 0)]
    [InlineData("READING", 3, 2)]
    [InlineData("READING", 0, 1000)]
    public async Task InvalidProgressIsRejected(string stage, int completed, int total)
    {
        await Assert.ThrowsAsync<BusinessException>(() => Relay(
            $"event: progress\ndata: {{\"stage\":\"{stage}\",\"completed\":{completed},\"total\":{total}}}\n\n",
            (_, _) => Task.CompletedTask, (_, _) => Task.CompletedTask));
    }
}

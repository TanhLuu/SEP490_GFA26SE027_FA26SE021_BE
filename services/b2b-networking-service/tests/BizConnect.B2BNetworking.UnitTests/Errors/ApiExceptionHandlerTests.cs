using BizConnect.B2BNetworking.API.Errors;
using BizConnect.B2BNetworking.Application.Common;
using BizConnect.Http;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Errors;

public sealed class ApiExceptionHandlerTests
{
    private const string Prefix = "{\"type\":\"https://tools.ietf.org/html/rfc9110#section-";

    private sealed class CaptureLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Entries.Add((logLevel, formatter(state, exception)));
    }

    private static async Task<(bool Handled, int Status, string? ContentType, string Body, List<(LogLevel Level, string Message)> Logs)> Handle(Exception exception)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddProblemDetails();
        await using var provider = services.BuildServiceProvider();
        var logger = new CaptureLogger<ApiExceptionHandler>();
        var handler = new ApiExceptionHandler(provider.GetRequiredService<IProblemDetailsService>(), logger);
        var context = new DefaultHttpContext { RequestServices = provider, TraceIdentifier = "trace-1" };
        context.Response.Body = new MemoryStream();
        var handled = await handler.TryHandleAsync(context, exception, default);
        context.Response.Body.Position = 0;
        var body = await new StreamReader(context.Response.Body, System.Text.Encoding.UTF8).ReadToEndAsync();
        return (handled, context.Response.StatusCode, context.Response.ContentType, body, logger.Entries);
    }

    [Fact]
    public async Task RequestFailure_WritesItsStatusAndCodeWithTraceId()
    {
        var result = await Handle(new RequestFailure(400, "INVALID_REQUEST"));

        Assert.True(result.Handled);
        Assert.Equal(400, result.Status);
        Assert.Equal("application/problem+json", result.ContentType);
        Assert.Equal(Prefix + "15.5.1\",\"title\":\"INVALID_REQUEST\",\"status\":400,\"code\":\"INVALID_REQUEST\",\"traceId\":\"trace-1\"}", result.Body);
        var log = Assert.Single(result.Logs);
        Assert.Equal(LogLevel.Warning, log.Level);
        Assert.Equal("Request failed INVALID_REQUEST trace-1", log.Message);
    }

    [Fact]
    public async Task RequestFailure_WithServiceUnavailableStatus_KeepsStatusAndCode()
    {
        var result = await Handle(new RequestFailure(503, "DEPENDENCY_UNAVAILABLE"));

        Assert.Equal(503, result.Status);
        Assert.Equal(Prefix + "15.6.4\",\"title\":\"DEPENDENCY_UNAVAILABLE\",\"status\":503,\"code\":\"DEPENDENCY_UNAVAILABLE\",\"traceId\":\"trace-1\"}", result.Body);
    }

    [Fact]
    public async Task UnexpectedException_ReturnsSafe500WithoutLeakingTheMessage()
    {
        var result = await Handle(new InvalidOperationException("secret internal detail"));

        Assert.True(result.Handled);
        Assert.Equal(500, result.Status);
        Assert.Equal("application/problem+json", result.ContentType);
        Assert.Equal(Prefix + "15.6.1\",\"title\":\"UNEXPECTED_ERROR\",\"status\":500,\"code\":\"UNEXPECTED_ERROR\",\"traceId\":\"trace-1\"}", result.Body);
        Assert.DoesNotContain("secret", result.Body);
        var log = Assert.Single(result.Logs);
        Assert.Equal(LogLevel.Warning, log.Level);
        Assert.Equal("Request failed UNEXPECTED_ERROR trace-1", log.Message);
        Assert.DoesNotContain("secret", log.Message);
    }
}

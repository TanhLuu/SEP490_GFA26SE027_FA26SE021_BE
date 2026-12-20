using BizConnect.CommunityEvent.API.Errors;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Errors;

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
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context => context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier);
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
    public async Task ForbiddenWithCode_KeepsTitleCodeAndTraceId()
    {
        var result = await Handle(new ForbiddenException("MEMBERSHIP_REQUIRED"));

        Assert.True(result.Handled);
        Assert.Equal(403, result.Status);
        Assert.Equal("application/problem+json", result.ContentType);
        Assert.Equal(Prefix + "15.5.4\",\"title\":\"MEMBERSHIP_REQUIRED\",\"status\":403,\"code\":\"MEMBERSHIP_REQUIRED\",\"traceId\":\"trace-1\"}", result.Body);
        var log = Assert.Single(result.Logs);
        Assert.Equal(LogLevel.Warning, log.Level);
        Assert.Equal("Request failed with status 403; trace trace-1", log.Message);
    }

    [Fact]
    public async Task ForbiddenWithoutCode_KeepsDefaultTitleAndNoCode()
    {
        var result = await Handle(new ForbiddenException());

        Assert.Equal(403, result.Status);
        Assert.Equal(Prefix + "15.5.4\",\"title\":\"Access denied\",\"status\":403,\"traceId\":\"trace-1\"}", result.Body);
    }

    [Fact]
    public async Task InputValidation_CarriesCodeFieldAndTraceId()
    {
        var result = await Handle(new InputValidationException("TITLE_REQUIRED", "title"));

        Assert.Equal(400, result.Status);
        Assert.Equal(Prefix + "15.5.1\",\"title\":\"TITLE_REQUIRED\",\"status\":400,\"code\":\"TITLE_REQUIRED\",\"field\":\"title\",\"traceId\":\"trace-1\"}", result.Body);
    }

    [Fact]
    public async Task QuotaAndPaymentConflict_KeepTheirCodesAndDetail()
    {
        var quota = await Handle(new EventQuotaExceededException());
        Assert.Equal(409, quota.Status);
        Assert.Equal(Prefix + "15.5.10\",\"title\":\"Monthly event quota exceeded\",\"status\":409,\"code\":\"EVENT_QUOTA_EXCEEDED\",\"traceId\":\"trace-1\"}", quota.Body);

        var payment = await Handle(new EventPaymentConflictException("EVENT_PAYMENT_ALREADY_COLLECTED"));
        Assert.Equal(409, payment.Status);
        Assert.Equal(Prefix + "15.5.10\",\"title\":\"EVENT_PAYMENT_ALREADY_COLLECTED\",\"status\":409,\"detail\":\"Sự kiện đã có khoản phí được thanh toán nên không thể hủy.\",\"code\":\"EVENT_PAYMENT_ALREADY_COLLECTED\",\"traceId\":\"trace-1\"}", payment.Body);
    }

    [Fact]
    public async Task UnexpectedException_ReturnsSafe500WithoutLeakingTheMessage()
    {
        var result = await Handle(new InvalidOperationException("secret internal detail"));

        Assert.Equal(500, result.Status);
        Assert.Equal(Prefix + "15.6.1\",\"title\":\"An unexpected error occurred\",\"status\":500,\"traceId\":\"trace-1\"}", result.Body);
        Assert.DoesNotContain("secret", result.Body);
        Assert.DoesNotContain("secret", Assert.Single(result.Logs).Message);
    }

    [Fact]
    public async Task TenantStorageUnavailable_Returns503WithFixedDetail()
    {
        var result = await Handle(new InvalidOperationException("outer", new BizConnect.Tenancy.TenantStorageUnavailableException(Guid.NewGuid())));

        Assert.Equal(503, result.Status);
        Assert.Equal(Prefix + "15.6.4\",\"title\":\"TENANT_STORAGE_UNAVAILABLE\",\"status\":503,\"detail\":\"Dữ liệu của hiệp hội đang được khởi tạo hoặc bảo trì. Vui lòng thử lại sau.\",\"code\":\"TENANT_STORAGE_UNAVAILABLE\",\"traceId\":\"trace-1\"}", result.Body);
    }
}

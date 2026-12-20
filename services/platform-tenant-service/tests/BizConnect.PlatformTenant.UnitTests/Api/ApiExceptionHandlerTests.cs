using BizConnect.PlatformTenant.API.ErrorHandling;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Domain.Rules;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Api;

public sealed class ApiExceptionHandlerTests
{
    private const string Prefix = "{\"type\":\"https://tools.ietf.org/html/rfc9110#section-";

    private sealed class CaptureLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message, Exception? Exception)> Entries { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Entries.Add((logLevel, formatter(state, exception), exception));
    }

    private static async Task<(bool Handled, int Status, string? ContentType, string Body, List<(LogLevel Level, string Message, Exception? Exception)> Logs)> Handle(Exception exception)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddProblemDetails();
        await using var provider = services.BuildServiceProvider();
        var logger = new CaptureLogger<ApiExceptionHandler>();
        var handler = new ApiExceptionHandler(provider.GetRequiredService<IProblemDetailsService>(), logger);
        var context = new DefaultHttpContext { RequestServices = provider, Request = { Path = "/api/test" }, TraceIdentifier = "trace-1" };
        context.Response.Body = new MemoryStream();
        var handled = await handler.TryHandleAsync(context, exception, default);
        context.Response.Body.Position = 0;
        var body = await new StreamReader(context.Response.Body, System.Text.Encoding.UTF8).ReadToEndAsync();
        return (handled, context.Response.StatusCode, context.Response.ContentType, body, logger.Entries);
    }

    [Fact]
    public async Task Forbidden_KeepsStatusTitleDetailAndInstance()
    {
        var result = await Handle(new ForbiddenException("forbidden message"));

        Assert.True(result.Handled);
        Assert.Equal(403, result.Status);
        Assert.Equal("application/problem+json", result.ContentType);
        Assert.Equal(Prefix + "15.5.4\",\"title\":\"Access denied\",\"status\":403,\"detail\":\"forbidden message\",\"instance\":\"/api/test\"}", result.Body);
        Assert.Empty(result.Logs);
    }

    [Fact]
    public async Task ConflictWithCode_AddsCodeAndDoesNotLog()
    {
        var result = await Handle(new ConflictException("conflict message", "CONFLICT_CODE"));

        Assert.Equal(409, result.Status);
        Assert.Equal(Prefix + "15.5.10\",\"title\":\"Resource conflict\",\"status\":409,\"detail\":\"conflict message\",\"instance\":\"/api/test\",\"code\":\"CONFLICT_CODE\"}", result.Body);
        Assert.Empty(result.Logs);
    }

    [Fact]
    public async Task ApplicationValidationWithCode_AddsCode()
    {
        var result = await Handle(new ApplicationValidationException("validation message", "VAL_CODE"));

        Assert.Equal(400, result.Status);
        Assert.Equal(Prefix + "15.5.1\",\"title\":\"Validation failed\",\"status\":400,\"detail\":\"validation message\",\"instance\":\"/api/test\",\"code\":\"VAL_CODE\"}", result.Body);
        Assert.Empty(result.Logs);
    }

    [Fact]
    public async Task AiAdministrationFailure_CarriesStatusTitleDetailAndCode()
    {
        var result = await Handle(new AiAdministrationFailure(503, "AI_ADMIN_UNAVAILABLE"));

        Assert.Equal(503, result.Status);
        Assert.Equal(Prefix + "15.6.4\",\"title\":\"AI administration request failed\",\"status\":503,\"detail\":\"AI administration request failed.\",\"instance\":\"/api/test\",\"code\":\"AI_ADMIN_UNAVAILABLE\"}", result.Body);
    }

    [Fact]
    public async Task DbUpdateException_Is409WithFixedDetailAndNoCode()
    {
        var result = await Handle(new DbUpdateException("db secret message"));

        Assert.Equal(409, result.Status);
        Assert.Equal(Prefix + "15.5.10\",\"title\":\"Resource conflict\",\"status\":409,\"detail\":\"The operation conflicts with current data. Reload and retry.\",\"instance\":\"/api/test\"}", result.Body);
        Assert.DoesNotContain("secret", result.Body);
        Assert.Empty(result.Logs);
    }

    [Fact]
    public async Task DomainValidationWithField_AddsProfileFieldCodeAndField()
    {
        var result = await Handle(new DomainValidationException("field message") { Field = "email" });

        Assert.Equal(400, result.Status);
        Assert.Equal(Prefix + "15.5.1\",\"title\":\"Validation failed\",\"status\":400,\"detail\":\"field message\",\"instance\":\"/api/test\",\"code\":\"PROFILE_FIELD_INVALID\",\"field\":\"email\"}", result.Body);
    }

    [Fact]
    public async Task UnexpectedException_IsLoggedAsErrorAndReturnsFixed500Detail()
    {
        var exception = new InvalidOperationException("secret internal detail");
        var result = await Handle(exception);

        Assert.Equal(500, result.Status);
        Assert.Equal(Prefix + "15.6.1\",\"title\":\"An unexpected error occurred\",\"status\":500,\"detail\":\"The server could not complete the request.\",\"instance\":\"/api/test\"}", result.Body);
        Assert.DoesNotContain("secret", result.Body);
        var log = Assert.Single(result.Logs);
        Assert.Equal(LogLevel.Error, log.Level);
        Assert.Same(exception, log.Exception);
        Assert.Equal("Unhandled PlatformTenant API exception.", log.Message);
    }
}

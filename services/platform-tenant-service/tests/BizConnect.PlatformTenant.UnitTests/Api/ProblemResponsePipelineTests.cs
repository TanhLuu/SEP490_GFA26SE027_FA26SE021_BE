using BizConnect.PlatformTenant.Application.Common;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;
using PlatformHandler = BizConnect.PlatformTenant.API.ErrorHandling.ApiExceptionHandler;
using PlatformValidation = BizConnect.PlatformTenant.Application.Common.ApplicationValidationException;

namespace BizConnect.PlatformTenant.UnitTests.Api;

/// <summary>End-to-end check that the real exception handler middleware writes the exact response body and status
/// for representative exceptions through the shared ProblemResponses helper.</summary>
public sealed class ProblemResponsePipelineTests
{
    [Fact]
    public async Task HandledExceptions_ProduceTheExactProblemJsonResponse()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<PlatformHandler>();
        var app = builder.Build();
        app.UseExceptionHandler();
        app.MapGet("/validation", () => { throw new PlatformValidation("validation message", "VAL_CODE"); });
        app.MapGet("/conflict", () => { throw new ConflictException("conflict message", "CONFLICT_CODE"); });
        app.MapGet("/boom", () => { throw new InvalidOperationException("secret internal detail"); });
        await app.StartAsync();
        try
        {
            var url = app.Urls.First();
            using var http = new HttpClient();
            var validation = await http.GetAsync(url + "/validation");
            Assert.Equal(400, (int)validation.StatusCode);
            Assert.Equal("application/problem+json", validation.Content.Headers.ContentType?.MediaType);
            Assert.Equal("{\"type\":\"https://tools.ietf.org/html/rfc9110#section-15.5.1\",\"title\":\"Validation failed\",\"status\":400,\"detail\":\"validation message\",\"instance\":\"/validation\",\"code\":\"VAL_CODE\"}", await validation.Content.ReadAsStringAsync());

            var conflict = await http.GetAsync(url + "/conflict");
            Assert.Equal(409, (int)conflict.StatusCode);
            Assert.Equal("{\"type\":\"https://tools.ietf.org/html/rfc9110#section-15.5.10\",\"title\":\"Resource conflict\",\"status\":409,\"detail\":\"conflict message\",\"instance\":\"/conflict\",\"code\":\"CONFLICT_CODE\"}", await conflict.Content.ReadAsStringAsync());

            var boom = await http.GetAsync(url + "/boom");
            Assert.Equal(500, (int)boom.StatusCode);
            var body = await boom.Content.ReadAsStringAsync();
            Assert.Equal("{\"type\":\"https://tools.ietf.org/html/rfc9110#section-15.6.1\",\"title\":\"An unexpected error occurred\",\"status\":500,\"detail\":\"The server could not complete the request.\",\"instance\":\"/boom\"}", body);
            Assert.DoesNotContain("secret", body);
        }
        finally
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
    }
}

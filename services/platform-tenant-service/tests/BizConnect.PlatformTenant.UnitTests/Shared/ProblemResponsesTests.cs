using System.Text;
using BizConnect.Http;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Shared;

public sealed class ProblemResponsesTests
{
    private static async Task<(ServiceProvider Provider, DefaultHttpContext Context)> ContextAsync(bool customize = false)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        if (customize)
            services.AddProblemDetails(options => options.CustomizeProblemDetails = c => c.ProblemDetails.Extensions["traceId"] = c.HttpContext.TraceIdentifier);
        else
            services.AddProblemDetails();
        var provider = services.BuildServiceProvider();
        await Task.CompletedTask;
        var context = new DefaultHttpContext { RequestServices = provider, TraceIdentifier = "trace-1" };
        context.Response.Body = new MemoryStream();
        return (provider, context);
    }

    private static async Task<string> BodyAsync(HttpContext context)
    {
        context.Response.Body.Position = 0;
        return await new StreamReader(context.Response.Body, Encoding.UTF8).ReadToEndAsync();
    }

    [Fact]
    public void Problem_SetsStatusTitleDetailInstanceAndOrderedExtensions()
    {
        var problem = ProblemResponses.Problem(400, "Title", "detail", "/api/x", code: "CODE", traceId: "trace-1");
        problem.Extensions["field"] = "name";

        Assert.Equal(400, problem.Status);
        Assert.Equal("Title", problem.Title);
        Assert.Equal("detail", problem.Detail);
        Assert.Equal("/api/x", problem.Instance);
        Assert.Equal(["code", "traceId", "field"], problem.Extensions.Keys.ToArray());
        Assert.Equal("CODE", problem.Extensions["code"]);
        Assert.Equal("trace-1", problem.Extensions["traceId"]);
        Assert.Equal("name", problem.Extensions["field"]);
    }

    [Fact]
    public void Problem_OmitsExtensionsWhenNotGiven()
    {
        var problem = ProblemResponses.Problem(404, "Not found");

        Assert.Null(problem.Detail);
        Assert.Null(problem.Instance);
        Assert.Empty(problem.Extensions);
    }

    [Fact]
    public async Task WriteAsync_SetsStatusCodeWritesProblemJsonAndReturnsCompletedTask()
    {
        var (provider, context) = await ContextAsync();
        await using var _ = provider;

        await ProblemResponses.WriteAsync(provider.GetRequiredService<IProblemDetailsService>(), context, ProblemResponses.Problem(400, "T", code: "C"));

        Assert.Equal(400, context.Response.StatusCode);
        Assert.Equal("application/problem+json", context.Response.ContentType);
        Assert.Equal("{\"type\":\"https://tools.ietf.org/html/rfc9110#section-15.5.1\",\"title\":\"T\",\"status\":400,\"code\":\"C\"}", await BodyAsync(context));
    }

    [Fact]
    public async Task TryWriteAsync_ReturnsTrueAndHonoursProblemDetailsCustomization()
    {
        var (provider, context) = await ContextAsync(customize: true);
        await using var _ = provider;

        var written = await ProblemResponses.TryWriteAsync(provider.GetRequiredService<IProblemDetailsService>(), context, ProblemResponses.Problem(409, "Conflict", code: "CONFLICT"));

        Assert.True(written);
        Assert.Equal(409, context.Response.StatusCode);
        Assert.Equal("{\"type\":\"https://tools.ietf.org/html/rfc9110#section-15.5.10\",\"title\":\"Conflict\",\"status\":409,\"code\":\"CONFLICT\",\"traceId\":\"trace-1\"}", await BodyAsync(context));
    }
}

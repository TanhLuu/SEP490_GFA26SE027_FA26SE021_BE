using BizConnect.CommunityEvent.API.Errors;
using BizConnect.CommunityEvent.API.Security;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.UnitTests.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Security;

public sealed class CommunityTenantAccessTests
{
    [Theory]
    [InlineData("BUSINESS_OWNER", "GET", "/api/tenants/{id}/content/feed")]
    [InlineData("BUSINESS_OWNER", "GET", "/api/tenants/{id}/content/feed/123/files/456")]
    [InlineData("BUSINESS_OWNER", "GET", "/api/tenants/{id}/events/available")]
    [InlineData("BUSINESS_OWNER", "POST", "/api/tenants/{id}/events/123/registrations")]
    [InlineData("BUSINESS_OWNER", "GET", "/api/tenants/{id}/surveys/available")]
    [InlineData("BUSINESS_OWNER", "POST", "/api/tenants/{id}/voting-sessions/123/votes")]
    [InlineData(null, "GET", "/api/public/tenants/{id}/landing")]
    [InlineData(null, "GET", "/api/public/tenants/{id}/articles/123/files/456")]
    [InlineData("ASSOCIATION_ADMIN", "GET", "/api/public/tenants/{id}/articles")]
    public async Task Suspended_content_is_rejected_before_the_handler(string? role, string method, string path)
    {
        var actor = new TestActor { Role = role, IsAuthenticated = role is not null };
        var policy = new PackagePolicy { TenantStatus = "SUSPENDED" };
        var called = false;
        var middleware = new CommunityTenantAccessMiddleware(_ => { called = true; return Task.CompletedTask; });
        var error = await Assert.ThrowsAsync<ForbiddenException>(() => middleware.InvokeAsync(Context(method, path), actor, policy));
        Assert.Equal("TENANT_NOT_ACTIVE", error.Code);
        Assert.False(called);
    }

    [Theory]
    [InlineData("ASSOCIATION_ADMIN")]
    [InlineData("CUSTOM")]
    public async Task Staff_can_read_history_but_cannot_write(string role)
    {
        var policy = new PackagePolicy { TenantStatus = "SUSPENDED", Failure = new ForbiddenException("TENANT_NOT_ACTIVE") };
        var called = 0;
        var middleware = new CommunityTenantAccessMiddleware(_ => { called++; return Task.CompletedTask; });
        await middleware.InvokeAsync(Context("GET", "/api/tenants/{id}/articles"), new TestActor { Role = role }, policy);
        var denied = await Assert.ThrowsAsync<ForbiddenException>(() => middleware.InvokeAsync(Context("POST", "/api/tenants/{id}/articles"), new TestActor { Role = role }, policy));
        Assert.Equal("TENANT_NOT_ACTIVE", denied.Code);
        Assert.Equal(1, called);
    }

    [Fact]
    public async Task Active_consumer_proceeds_and_internal_callbacks_do_not_consult_status()
    {
        var called = 0;
        var middleware = new CommunityTenantAccessMiddleware(_ => { called++; return Task.CompletedTask; });
        await middleware.InvokeAsync(Context("GET", "/api/tenants/{id}/content/feed"), new TestActor { Role = "BUSINESS_OWNER" }, new PackagePolicy());
        await middleware.InvokeAsync(Context("POST", "/api/internal/tenants/{id}/payments"), new TestActor(), new UnavailablePackagePolicy());
        Assert.Equal(2, called);
    }

    [Fact]
    public async Task Dependency_failure_does_not_allow_a_consumer_read()
    {
        var called = false;
        var middleware = new CommunityTenantAccessMiddleware(_ => { called = true; return Task.CompletedTask; });
        await Assert.ThrowsAsync<ExternalDependencyUnavailableException>(() => middleware.InvokeAsync(Context("GET", "/api/public/tenants/{id}/articles"), new TestActor { IsAuthenticated = false }, new UnavailablePackagePolicy()));
        Assert.False(called);
    }

    [Fact]
    public async Task Suspension_is_returned_as_a_stable_403_problem_code()
    {
        var problems = new CapturedProblems();
        var context = new DefaultHttpContext();
        var handler = new ApiExceptionHandler(problems, NullLogger<ApiExceptionHandler>.Instance);
        await handler.TryHandleAsync(context, new ForbiddenException("TENANT_NOT_ACTIVE"), default);
        Assert.Equal(403, context.Response.StatusCode);
        Assert.Equal("TENANT_NOT_ACTIVE", problems.Value?.Extensions["code"]);
    }

    private static DefaultHttpContext Context(string method, string path)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = path.Replace("{id}", TestData.Tenant.ToString("D"));
        context.Request.RouteValues["tenantId"] = TestData.Tenant;
        return context;
    }

    private sealed class CapturedProblems : IProblemDetailsService
    {
        public ProblemDetails? Value { get; private set; }
        public ValueTask WriteAsync(ProblemDetailsContext context) { Value = context.ProblemDetails; return ValueTask.CompletedTask; }
        public ValueTask<bool> TryWriteAsync(ProblemDetailsContext context) { Value = context.ProblemDetails; return ValueTask.FromResult(true); }
    }
}

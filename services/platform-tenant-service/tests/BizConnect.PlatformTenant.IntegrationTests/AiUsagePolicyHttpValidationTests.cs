using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Security.Claims;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.API.Controllers;
using BizConnect.PlatformTenant.Application.AiAdministration;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

// Real MVC JSON binding and recursive DTO validation, without DB or external AI writes.
public sealed class AiUsagePolicyHttpValidationTests
{
    [Theory]
    [InlineData(30, 200)]
    [InlineData(600, 200)]
    [InlineData(86400, 200)]
    [InlineData(604800, 200)]
    [InlineData(2592000, 200)]
    [InlineData(29, 200)]
    [InlineData(2592001, 200)]
    public async Task PublicPutForwardsPolicyWithoutDuplicatingAiValidation(int seconds, int status)
    {
        var mediator = DispatchProxy.Create<IMediator, PolicyMediator>();
        var recorder = (PolicyMediator)mediator;
        using var host = await new HostBuilder().ConfigureWebHost(web => web.UseTestServer()
            .ConfigureServices(services => {
                services.AddControllers().AddApplicationPart(typeof(AdminAiController).Assembly);
                services.AddAuthorization(options => options.AddPolicy(AuthorizationPolicies.SuperAdminOnly,
                    policy => policy.RequireAuthenticatedUser().RequireRole("SUPER_ADMIN")));
                services.AddSingleton(mediator);
            }).Configure(app => {
                app.UseRouting();
                app.Use((context, next) => {
                    context.User = new ClaimsPrincipal(new ClaimsIdentity([
                        new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
                        new Claim(ClaimTypes.Role, "SUPER_ADMIN")], "isolated-test"));
                    return next(context);
                });
                app.UseAuthorization();
                app.UseEndpoints(endpoints => endpoints.MapControllers());
            })).StartAsync();
        using var http = host.GetTestClient();
        var configuration = new AiUsageConfiguration("STANDARD", 768, 1280, 512, 768, 96, 256, 128, 2000, 6000, 3000, true, seconds, 1, 10, 2);
        var body = new AiUsagePolicyRequest(Guid.NewGuid(), 3, configuration);
        var response = await http.PutAsJsonAsync("/api/admin/platform/ai/usage-policy", body);
        Assert.Equal((HttpStatusCode)status, response.StatusCode);
        if (status == 200)
            Assert.Equal(seconds, Assert.IsType<AiUsagePolicyRequest>(recorder.Command!.Body).Configuration!.CacheSeconds);
        else
            Assert.Null(recorder.Command);
    }

    public class PolicyMediator : DispatchProxy
    {
        public AiAdminCommand? Command;
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            Command = Assert.IsType<AiAdminCommand>(args![0]);
            var body = Assert.IsType<AiUsagePolicyRequest>(Command.Body);
            return Task.FromResult<object>(new AiUsagePolicyResponse(new(4, body.Configuration!, null, DateTimeOffset.UtcNow)));
        }
    }
}

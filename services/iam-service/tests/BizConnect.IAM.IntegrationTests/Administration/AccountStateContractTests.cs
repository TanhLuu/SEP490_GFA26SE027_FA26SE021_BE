using System.Reflection;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json.Serialization;
using BizConnect.IAM.API.Controllers;
using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Application.Features.Administration.Commands.ChangeAccountState;
using BizConnect.IAM.Application.Features.Authorization;
using MediatR;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Administration;

// MVC binding with a recording mediator and test authentication only.
// No production startup, application handler, PostgreSQL connection or database writes.
public sealed class AccountStateContractTests
{
    [Fact]
    public void Administrative_state_routes_keep_suspend_reactivate_deactivate_and_remove_lock_unlock()
    {
        var routes = typeof(AdminAccountsController).GetMethods()
            .SelectMany(m => m.GetCustomAttributes<HttpPostAttribute>())
            .Select(a => a.Template).ToArray();
        Assert.Contains("{id:guid}/suspend", routes);
        Assert.Contains("{id:guid}/reactivate", routes);
        Assert.Contains("{id:guid}/deactivate", routes);
        Assert.Contains("{id:guid}/sessions/revoke", routes);
        Assert.DoesNotContain("{id:guid}/lock", routes);
        Assert.DoesNotContain("{id:guid}/unlock", routes);
        foreach (var name in new[] { "Suspend", "Reactivate", "Deactivate" })
        {
            var method = typeof(AdminAccountsController).GetMethod(name)!;
            var request = Assert.Single(method.GetParameters(), p => p.Name == "request");
            Assert.Equal(typeof(VersionRequest), request.ParameterType);
            Assert.Null(request.ParameterType.GetProperty("Reason"));
        }
    }

    [Theory]
    [InlineData("suspend")]
    [InlineData("reactivate")]
    [InlineData("deactivate")]
    public async Task Version_only_json_reaches_state_command_without_a_reason(string action)
    {
        var mediator = DispatchProxy.Create<IMediator, RecordingMediator>();
        var recording = (RecordingMediator)mediator;
        using var server = CreateServer(mediator);
        using var client = server.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("BindingTest");
        var id = Guid.NewGuid();

        var response = await client.PostAsJsonAsync($"/api/admin/accounts/{id}/{action}", new { version = 7 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var command = Assert.IsType<ChangeAccountStateCommand>(recording.Command);
        Assert.Equal(id, command.AccountId);
        Assert.Equal(action, command.Action);
        Assert.Equal(7, command.Request.Version);
    }

    [Fact]
    public async Task Removed_reason_field_is_rejected_without_dispatching_a_state_command()
    {
        var mediator = DispatchProxy.Create<IMediator, RecordingMediator>();
        using var server = CreateServer(mediator);
        using var client = server.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("BindingTest");

        var response = await client.PostAsJsonAsync($"/api/admin/accounts/{Guid.NewGuid()}/suspend", new { version = 7, reason = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(((RecordingMediator)mediator).Command);
    }

    [Fact]
    public async Task Removing_reason_does_not_allow_anonymous_state_mutation()
    {
        var mediator = DispatchProxy.Create<IMediator, RecordingMediator>();
        using var server = CreateServer(mediator);
        using var client = server.CreateClient();

        var response = await client.PostAsJsonAsync($"/api/admin/accounts/{Guid.NewGuid()}/suspend", new { version = 7 });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(((RecordingMediator)mediator).Command);
    }

    private static TestServer CreateServer(IMediator mediator) => new(new WebHostBuilder()
        .ConfigureServices(services =>
        {
            services.AddSingleton(mediator);
            services.AddControllers().AddApplicationPart(typeof(AdminAccountsController).Assembly)
                .AddJsonOptions(options => options.JsonSerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow);
            services.AddAuthentication("BindingTest").AddScheme<AuthenticationSchemeOptions, BindingAuthentication>("BindingTest", _ => { });
            services.AddAuthorization();
        })
        .Configure(app =>
        {
            app.UseRouting();
            app.UseAuthentication();
            app.UseAuthorization();
            app.UseEndpoints(endpoints => endpoints.MapControllers());
        }));

    public class RecordingMediator : DispatchProxy
    {
        public ChangeAccountStateCommand? Command { get; private set; }
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name != "Send" || args?[0] is not ChangeAccountStateCommand command)
                throw new NotSupportedException("Only account state command binding is exercised.");
            Command = command;
            var now = DateTimeOffset.UtcNow;
            return Task.FromResult(new AdminAccountView(command.AccountId, "target@example.test", "Target", null,
                "ACTIVE", true, "SELF_REGISTRATION", now, now, 8, null, false, 0));
        }
    }

    private sealed class BindingAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger, UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync() => Task.FromResult(
            Request.Headers.Authorization == "BindingTest"
                ? AuthenticateResult.Success(new(new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, "binding-test") }, Scheme.Name)), Scheme.Name))
                : AuthenticateResult.NoResult());
    }
}

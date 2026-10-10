using System.Net;
using System.Net.Http.Json;
using BizConnect.Notification.API.Controllers;
using BizConnect.Notification.API.Security;
using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Application.Features.EmailTemplates.Commands.CreateTemplateVersion;
using BizConnect.Notification.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Reconciliation;
using Xunit;

namespace BizConnect.Notification.IntegrationTests;

public sealed class TemplateApiContractTests
{
    [Fact]
    public async Task Real_controller_accepts_content_without_locale_and_still_rejects_missing_subject()
    {
        // Exercise MVC binding without starting Program, accessing PostgreSQL or sending email.
        var calls = new List<CreateTemplateVersionCommand>();
        var mediator = Sender.Create(message =>
        {
            var command = Assert.IsType<CreateTemplateVersionCommand>(message);
            calls.Add(command);
            TemplatePolicy.Validate("PASSWORD_RESET_EMAIL", command.Request);
            return new TemplateVersionView(Guid.NewGuid(), 1, NotificationChannel.EMAIL,
                command.Request.SubjectTemplate, command.Request.BodyTemplate, false, DateTimeOffset.UtcNow, null);
        });
        using var server = new TestServer(new WebHostBuilder().ConfigureServices(services =>
        {
            services.AddSingleton(mediator);
            services.AddControllers().AddApplicationPart(typeof(EmailTemplatesController).Assembly);
            services.AddAuthorization(options => options.AddPolicy(NotificationAuthentication.AdminPolicy,
                policy => policy.RequireAssertion(_ => true)));
        }).Configure(app =>
        {
            app.UseRouting(); app.UseAuthorization(); app.UseEndpoints(endpoints => endpoints.MapControllers());
        }));
        using var client = server.CreateClient();
        var path = $"/api/admin/email-templates/{Guid.NewGuid()}/versions";
        var response = await client.PostAsJsonAsync(path, new { subjectTemplate = "Security notice", bodyTemplate = "{{actionUrl}} {{expiresAt}}" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var view = await response.Content.ReadFromJsonAsync<TemplateVersionView>();
        Assert.Equal("Security notice", view!.SubjectTemplate);
        Assert.DoesNotContain("locale", await response.Content.ReadAsStringAsync());
        Assert.Single(calls);
        response = await client.PostAsJsonAsync(path, new { bodyTemplate = "{{actionUrl}} {{expiresAt}}" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Single(calls);
    }
}

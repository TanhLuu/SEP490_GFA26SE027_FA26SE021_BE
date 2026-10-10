using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;
using static BizConnect.Notification.IntegrationTests.AdministrationTestSupport;

namespace BizConnect.Notification.IntegrationTests;

public sealed class AdministrationApiTests
{
    [Fact,Trait("Suite","API")]
    public async Task Every_admin_operation_denies_anonymous_other_roles_and_untrusted_runtime_headers()
    {
        await using var fixture=new PostgresFixture(); await fixture.InitializeAsync();
        var template=Guid.NewGuid(); var version=Guid.NewGuid();
        var routes=new (HttpMethod Method,string Path)[] {
            (HttpMethod.Get,"/api/admin/email-configuration"),(HttpMethod.Put,"/api/admin/email-configuration"),
            (HttpMethod.Get,"/api/admin/email-configuration/providers"),(HttpMethod.Post,"/api/admin/email-configuration/activate"),
            (HttpMethod.Post,"/api/admin/email-configuration/deactivate"),(HttpMethod.Post,"/api/admin/email-configuration/test"),
            (HttpMethod.Get,"/api/admin/email-templates"),(HttpMethod.Get,$"/api/admin/email-templates/{template}"),
            (HttpMethod.Get,$"/api/admin/email-templates/{template}/versions"),(HttpMethod.Post,$"/api/admin/email-templates/{template}/versions"),
            (HttpMethod.Post,$"/api/admin/email-templates/{template}/versions/{version}/activate") };
        await using(var host=Host(fixture))
        {
            using var client=host.CreateClient();
            foreach(var role in new string?[]{null,"ASSOCIATION_ADMIN","BUSINESS_OWNER","CUSTOM_STAFF","WRONG_SCOPE","CUSTOM_SA","NO_ACCOUNT"})
            {
                client.DefaultRequestHeaders.Remove("X-Test-Actor"); if(role is not null) client.DefaultRequestHeaders.Add("X-Test-Actor",role);
                foreach(var route in routes)
                {
                    using var request=new HttpRequestMessage(route.Method,route.Path){Content=route.Method==HttpMethod.Get?null:JsonContent.Create(new{})};
                    using var response=await client.SendAsync(request); Assert.Equal(role is null?HttpStatusCode.Unauthorized:HttpStatusCode.Forbidden,response.StatusCode);
                    var body=await response.Content.ReadAsStringAsync(); Assert.Contains(role is null?"UNAUTHENTICATED":"FORBIDDEN",body);
                }
            }
            Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/health/live")).StatusCode);
        }
        await using(var host=Host(fixture,verifiedIdentity:false))
        {
            using var client=host.CreateClient(); client.DefaultRequestHeaders.Add("X-Test-Actor","SUPER_ADMIN");
            client.DefaultRequestHeaders.Add("X-Role","SUPER_ADMIN"); client.DefaultRequestHeaders.Authorization=new("Bearer","unsigned-client-authority");
            foreach(var route in routes)
            {
                using var request=new HttpRequestMessage(route.Method,route.Path){Content=route.Method==HttpMethod.Get?null:JsonContent.Create(new{role="SUPER_ADMIN"})};
                Assert.Equal(HttpStatusCode.Unauthorized,(await client.SendAsync(request)).StatusCode);
            }
        }
    }
    [Fact,Trait("Suite","API")]
    public async Task Super_admin_config_workflow_hides_secrets_rejects_stale_versions_and_verifies_controlled_transport()
    {
        await using var fixture=new PostgresFixture(); await fixture.InitializeAsync();
        await using var host=Host(fixture); using var client=host.CreateClient(); client.DefaultRequestHeaders.Add("X-Test-Actor","SUPER_ADMIN");
        var empty=await Read<ConfigurationState>(await client.GetAsync("/api/admin/email-configuration")); Assert.False(empty.Configured); Assert.Null(empty.Configuration);
        var providers=await Read<ProviderView[]>(await client.GetAsync("/api/admin/email-configuration/providers")); Assert.Equal("PLATFORM_SMTP",Assert.Single(providers).ProviderCode);
        var secret=Convert.ToBase64String(RandomNumberGenerator.GetBytes(24));
        var request=new SaveEmailConfiguration(null,null,"mail.example.test",2525,
            SmtpSecurityMode.STARTTLS,EmailAuthType.USER_PASSWORD,"mailer@example.test",secret,"mailer@example.test","BizConnect",null);
        var body=System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(request,Json))!.AsObject(); body.Remove("notificationProviderId");
        var created=await Read<EmailConfigurationView>(await client.PutAsJsonAsync("/api/admin/email-configuration",body,Json)); Assert.True(created.CredentialConfigured);
        var get=await client.GetStringAsync("/api/admin/email-configuration"); Assert.DoesNotContain(secret,get);
        foreach(var hidden in new[]{"credentialCiphertext","credentialKeyVersion","masterKey","password"}) Assert.DoesNotContain(hidden,get);
        var updated=await Read<EmailConfigurationView>(await client.PutAsJsonAsync("/api/admin/email-configuration",request with {Version=created.Version,Credential=""},Json));
        Assert.Equal(1,updated.Version); Assert.True(updated.CredentialConfigured);
        var conflict=await client.PutAsJsonAsync("/api/admin/email-configuration",request with {Version=0,Credential=null},Json);
        Assert.Equal(HttpStatusCode.Conflict,conflict.StatusCode); Assert.Contains("CONCURRENCY_CONFLICT",await conflict.Content.ReadAsStringAsync());
        foreach(var invalid in new[]{ request with {Version=updated.Version,Credential="********"},request with {Version=updated.Version,Credential=" "},
            request with {Version=updated.Version,Credential=null,SmtpPort=0},request with {Version=updated.Version,Credential=null,FromDisplayName="Name\r\nInjected"},
            request with {Version=updated.Version,Credential=null,NotificationProviderId=Guid.NewGuid()} })
        { var failure=await client.PutAsJsonAsync("/api/admin/email-configuration",invalid,Json); Assert.Equal(HttpStatusCode.BadRequest,failure.StatusCode); Assert.DoesNotContain(secret,await failure.Content.ReadAsStringAsync()); }
        using(var raw=new StringContent("{\"securityMode\":\"UNKNOWN\",\"credential\":\"never-echo-model-error\"}",System.Text.Encoding.UTF8,"application/json"))
        { var failure=await client.PutAsync("/api/admin/email-configuration",raw); Assert.Equal(HttpStatusCode.BadRequest,failure.StatusCode); Assert.DoesNotContain("never-echo-model-error",await failure.Content.ReadAsStringAsync()); }
        var replaced=await Read<EmailConfigurationView>(await client.PutAsJsonAsync("/api/admin/email-configuration",request with {Version=updated.Version,Credential=secret+"replacement"},Json));
        var active=await Read<EmailConfigurationView>(await client.PostAsJsonAsync("/api/admin/email-configuration/activate",new ConfigurationVersion(replaced.Version),Json)); Assert.Equal(CatalogStatus.ACTIVE,active.Status);
        var inactive=await Read<EmailConfigurationView>(await client.PostAsJsonAsync("/api/admin/email-configuration/deactivate",new ConfigurationVersion(active.Version),Json)); Assert.Equal(CatalogStatus.INACTIVE,inactive.Status); Assert.True(inactive.CredentialConfigured);
        var validation=await Read<ValidationView>(await client.PostAsync("/api/admin/email-configuration/test",null)); Assert.True(validation.ConfigurationValid); Assert.True(validation.ConnectionVerified);
        Assert.Equal("SMTP_VERIFIED",validation.Status);
        await using(var missingKeyHost=Host(fixture,configuredKey:false))
        {
            using var missing=missingKeyHost.CreateClient(); missing.DefaultRequestHeaders.Add("X-Test-Actor","SUPER_ADMIN");
            var response=await missing.PutAsJsonAsync("/api/admin/email-configuration",request with {Version=inactive.Version,Credential=secret},Json);
            Assert.Equal(HttpStatusCode.ServiceUnavailable,response.StatusCode); Assert.Contains("CREDENTIAL_ENCRYPTION_UNAVAILABLE",await response.Content.ReadAsStringAsync());
        }
        await using var db=fixture.Context(); Assert.Empty(await db.DeliveryAttempts.ToListAsync()); Assert.Single(await db.EmailConfigurations.ToListAsync());
        Assert.Equal(inactive.Version,(await db.EmailConfigurations.SingleAsync()).Version);
    }
    [Fact,Trait("Suite","API")]
    public async Task Super_admin_template_workflow_creates_activates_and_preserves_history_with_validation_and_conflicts()
    {
        await using var fixture=new PostgresFixture(); await fixture.InitializeAsync();
        await using var host=Host(fixture); using var client=host.CreateClient(); client.DefaultRequestHeaders.Add("X-Test-Actor","SUPER_ADMIN");
        var templates=await Read<TemplateView[]>(await client.GetAsync("/api/admin/email-templates")); Assert.Equal(6,templates.Length);
        var template=templates.Single(t=>t.Code=="EMAIL_VERIFICATION_EMAIL"); var path=$"/api/admin/email-templates/{template.NotificationTemplateId}";
        var detail=await Read<TemplateView>(await client.GetAsync(path)); Assert.Single(detail.Versions); Assert.Contains("actionUrl",detail.RequiredPlaceholders);
        var original=detail.Versions.Single();
        var first=await Read<TemplateVersionView>(await client.PostAsJsonAsync($"{path}/versions/{original.TemplateVersionId}/activate",new ActivateTemplateVersion(null),Json)); Assert.True(first.IsActive);
        var content=new NewTemplateVersion("Security notice","Hello {{displayName}}, {{actionUrl}} expires {{expiresAt}}.");
        var invalid=await client.PostAsJsonAsync($"{path}/versions",content with {BodyTemplate=content.BodyTemplate+" {{unknown}}"},Json);
        Assert.Equal(HttpStatusCode.BadRequest,invalid.StatusCode); Assert.Contains("TEMPLATE_PLACEHOLDER_INVALID",await invalid.Content.ReadAsStringAsync());
        var response=await client.PostAsJsonAsync($"{path}/versions",new { content.SubjectTemplate, content.BodyTemplate },Json); Assert.Equal(HttpStatusCode.Created,response.StatusCode);
        var created=await Read<TemplateVersionView>(response); Assert.Equal(2,created.VersionNo); Assert.False(created.IsActive);
        var activated=await Read<TemplateVersionView>(await client.PostAsJsonAsync($"{path}/versions/{created.TemplateVersionId}/activate",new ActivateTemplateVersion(first.TemplateVersionId),Json)); Assert.True(activated.IsActive);
        var stale=await client.PostAsJsonAsync($"{path}/versions/{original.TemplateVersionId}/activate",new ActivateTemplateVersion(first.TemplateVersionId),Json); Assert.Equal(HttpStatusCode.Conflict,stale.StatusCode);
        var versions=await Read<TemplateVersionView[]>(await client.GetAsync($"{path}/versions")); Assert.Equal(2,versions.Length); Assert.Single(versions,v=>v.IsActive);
        Assert.Equal(original.BodyTemplate,versions.Single(v=>v.TemplateVersionId==original.TemplateVersionId).BodyTemplate);
        Assert.NotNull(versions.Single(v=>v.TemplateVersionId==original.TemplateVersionId).ActivatedAt);
        Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync($"/api/admin/email-templates/{Guid.NewGuid()}")).StatusCode);
        var missing=await client.PostAsJsonAsync($"{path}/versions/{Guid.NewGuid()}/activate",new ActivateTemplateVersion(created.TemplateVersionId),Json); Assert.Equal(HttpStatusCode.NotFound,missing.StatusCode);
        var swagger=JsonDocument.Parse(await client.GetStringAsync("/swagger/v1/swagger.json")); Assert.Equal(10,swagger.RootElement.GetProperty("paths").EnumerateObject().Count());
        Assert.True(swagger.RootElement.GetProperty("components").GetProperty("securitySchemes").TryGetProperty("Bearer",out _));
    }
    private static async Task<T> Read<T>(HttpResponseMessage response)
    { response.EnsureSuccessStatusCode(); return (await response.Content.ReadFromJsonAsync<T>(Json))!; }
}

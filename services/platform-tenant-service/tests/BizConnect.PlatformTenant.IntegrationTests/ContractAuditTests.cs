using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;
using Microsoft.OpenApi.Extensions;
using Swashbuckle.AspNetCore.Swagger;
using Xunit;
using System.Text.Json;
using System.Text.RegularExpressions;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.IntegrationTests;

public sealed class ContractAuditTests
{
    [Fact]
    public async Task SubscriptionExtensions_RemainInRuntimeAndSnapshotContract_WithoutPublicRetryState()
    {
        await using var factory = new PlatformTenantWebApplicationFactory(true);
        var swagger = factory.Services.GetRequiredService<ISwaggerProvider>().GetSwagger("v1");
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "contracts", "api"))) directory = directory.Parent;
        Assert.NotNull(directory);
        var snapshot = await File.ReadAllTextAsync(Path.Combine(directory.FullName, "contracts/api/platform-tenant.openapi.json"));
        foreach (var contract in new[] { swagger.Serialize(OpenApiSpecVersion.OpenApi3_0, OpenApiFormat.Json), snapshot })
        {
            using var document = JsonDocument.Parse(contract);
            var schemas = document.RootElement.GetProperty("components").GetProperty("schemas");
            var properties = schemas.GetProperty("SubscriptionResponse").GetProperty("properties");
            foreach (var field in new[] { "operation", "cancelAtPeriodEnd", "cancellationReason", "cancelledAt", "paymentVerified" })
                Assert.True(properties.TryGetProperty(field, out _), $"Missing subscription field: {field}");
            Assert.Equal("boolean", properties.GetProperty("paymentVerified").GetProperty("type").GetString());
            Assert.Equal("boolean", properties.GetProperty("cancelAtPeriodEnd").GetProperty("type").GetString());
            Assert.Equal("#/components/schemas/SubscriptionOperation", properties.GetProperty("operation").GetProperty("$ref").GetString());
            Assert.Equal(new[] { "INITIAL", "RENEW", "CHANGE_PLAN" },
                schemas.GetProperty("SubscriptionOperation").GetProperty("enum").EnumerateArray().Select(value => value.GetString()));
            Assert.DoesNotContain("nextAttemptAt", contract, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("claimToken", contract, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("leaseUntil", contract, StringComparison.OrdinalIgnoreCase);
        }
        // PaymentVerified = BillingInvoiceId.HasValue is exercised by the DB/API roundtrips in SubscriptionApiTests.
    }

    [Fact]
    public async Task MarkdownContracts_CoverRoutesAndOnlyUseDeclaredRequestFields()
    {
        await using var factory = new PlatformTenantWebApplicationFactory(true);
        var swagger = factory.Services.GetRequiredService<ISwaggerProvider>().GetSwagger("v1");
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "contracts", "api"))) directory = directory.Parent;
        Assert.NotNull(directory);
        foreach (var relative in new[] { "contracts/api/PLATFORM_TENANT_API_FOR_FE.md", "services/platform-tenant-service/PLATFORM_TENANT_SWAGGER_TEST_GUIDE.md" })
        {
            var markdown = await File.ReadAllTextAsync(Path.Combine(directory.FullName, relative));
            foreach (Match fenced in Regex.Matches(markdown, @"```json\r?\n([\s\S]*?)\r?\n```"))
                using (JsonDocument.Parse(fenced.Groups[1].Value)) { }
            foreach (var (route, path) in swagger.Paths)
                foreach (var (method, operation) in path.Operations)
                {
                    var heading = $"### {method.ToString().ToUpperInvariant()} {route}";
                    Assert.Contains(heading, markdown);
                    if (operation.RequestBody is null) continue;
                    var start = markdown.IndexOf(heading, StringComparison.Ordinal);
                    var end = markdown.IndexOf("\n### ", start + heading.Length, StringComparison.Ordinal);
                    var section = end < 0 ? markdown[start..] : markdown[start..end];
                    var example = Regex.Match(section, @"```json\r?\n([\s\S]*?)\r?\n```");
                    Assert.True(example.Success, heading);
                    using var json = JsonDocument.Parse(example.Groups[1].Value);
                    var schema = operation.RequestBody.Content.First().Value.Schema;
                    if (schema.Reference is not null) schema = swagger.Components.Schemas[schema.Reference.Id];
                    Assert.All(json.RootElement.EnumerateObject(), property => Assert.Contains(property.Name, schema.Properties.Keys));
                }
        }
    }

    [Fact]
    public async Task IamDispatcher_DoesNotClaimUnknownEventTypes()
    {
        await using var factory = new PlatformTenantWebApplicationFactory(true);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        var unknown = OutboxMessage.Create(Guid.NewGuid(), "future.v1.Unknown", null, null, 1, "{}", DateTimeOffset.UtcNow);
        db.OutboxMessages.Add(unknown);
        await db.SaveChangesAsync();
        var result = await scope.ServiceProvider.GetRequiredService<IOutboxDispatcher>().DispatchDueAsync(default);
        Assert.Equal(0, result.Attempted);
        await db.Entry(unknown).ReloadAsync();
        Assert.Equal(OutboxMessageStatus.PENDING, unknown.Status);
        Assert.Equal(0, unknown.RetryCount);
    }

    [Fact]
    public async Task PublicContract_ContainsSubscriptionsAndNoTrustedCallbacks()
    {
        await using var factory = new PlatformTenantWebApplicationFactory(true);
        var swagger = factory.Services.GetRequiredService<ISwaggerProvider>().GetSwagger("v1");
        Assert.Contains("/api/tenants/{tenantId}/subscriptions/current", swagger.Paths.Keys);
        Assert.Contains("/api/tenants/{tenantId}/feature-settings", swagger.Paths.Keys);
        Assert.Contains("/api/tenants/{tenantId}/feature-settings/{featureCode}", swagger.Paths.Keys);
        foreach (var field in new[] { "isEnabled", "platformEnabled", "tenantEnabled", "operationalEnabled" })
            Assert.Contains(field, swagger.Components.Schemas["EffectiveFeatureResponse"].Properties.Keys);
        Assert.DoesNotContain(swagger.Paths.Keys, path => path.Contains("payment", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(swagger.Paths.Keys, path => path.Contains("transition", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("Bearer", swagger.Components.SecuritySchemes.Keys);
        Assert.Equal("string", swagger.Components.Schemas["TenantSubscriptionStatus"].Type);
        Assert.Contains("201", swagger.Paths["/api/tenants/{tenantId}/subscriptions/renew"].Operations[Microsoft.OpenApi.Models.OperationType.Post].Responses.Keys);
        var output = Environment.GetEnvironmentVariable("PLATFORM_TENANT_OPENAPI_OUTPUT");
        if (!string.IsNullOrWhiteSpace(output))
            await File.WriteAllTextAsync(output, swagger.Serialize(OpenApiSpecVersion.OpenApi3_0, OpenApiFormat.Json));
    }

    [Fact]
    public async Task DatabaseModel_HasExactlyOwnedTablesAndPendingUniqueness()
    {
        await using var factory = new PlatformTenantWebApplicationFactory(true);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        string[] expected = ["tenants", "tenant_profiles", "tenant_branding", "tenant_settings", "platform_plans", "plan_versions",
            "feature_definitions", "plan_version_features", "quota_definitions", "plan_version_quotas", "tenant_subscriptions",
            "tenant_feature_overrides", "tenant_quota_overrides", "tenant_status_history", "tenant_usage_snapshots", "support_requests",
            "support_access_grants", "tenant_export_packages", "inbox_messages", "outbox_messages", "association_registrations",
            "association_registration_documents", "association_registration_information_requests", "association_registration_history"];
        Assert.Equal(expected.Order(), db.Model.GetEntityTypes().Select(t => t.GetTableName()!).Order());
        var subscription = db.Model.FindEntityType(typeof(BizConnect.PlatformTenant.Domain.Entities.TenantSubscription))!;
        Assert.Contains(subscription.GetIndexes(), index => index.IsUnique && index.GetFilter() == "status = 'PENDING_PAYMENT'");
        Assert.True(subscription.FindProperty("Version")!.IsConcurrencyToken);
    }
}

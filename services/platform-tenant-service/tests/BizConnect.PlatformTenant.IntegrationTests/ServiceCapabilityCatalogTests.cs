using System.Text;
using BizConnect.PlatformTenant.Application.PlatformCatalog;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

public sealed class ServiceCapabilityCatalogTests
{
    [Fact]
    public void EmbeddedServiceDeclarations_KeepExistingBenefitsAndQuotaOwnership()
    {
        var catalog = ServiceCapabilityCatalog.LoadEmbedded();
        Assert.Equal(8, catalog.Features.Count);
        Assert.Equal(7, catalog.Features.Count(f => !f.IsCore));
        Assert.True(catalog.Features.Single(f => f.Code == "MEMBERSHIP_ACTIVATION").IsCore);
        Assert.Equal(5, catalog.Quotas.Count);
        Assert.Equal(3, catalog.Quotas.Count(q => q.FeatureCode == "AI_ACCESS"));
        Assert.Equal("Company & Membership", catalog.Features.Single(f => f.Code == "MEMBERSHIP_ACTIVATION").Consumer);
        Assert.Equal("Community & Event", catalog.Features.Single(f => f.Code == "EVENT_CREATION").Consumer);
        Assert.Equal("Community & Event", catalog.Features.Single(f => f.Code == "VOTING").Consumer);
        Assert.Equal("AI Service", catalog.Features.Single(f => f.Code == "AI_ACCESS").Consumer);
        Assert.Equal("B2B Networking", catalog.Features.Single(f => f.Code == "B2B_NETWORKING").Consumer);
        Assert.All(catalog.Features, f => { Assert.Null(f.Unit); Assert.Null(f.FeatureCode); });
        Assert.Equal("MEMBERSHIP_ACTIVATION", catalog.Quotas.Single(q => q.Code == "ACTIVE_MEMBERS").FeatureCode);
        Assert.Equal("EVENT_CREATION", catalog.Quotas.Single(q => q.Code == "EVENTS_PER_MONTH").FeatureCode);
        Assert.Equal("hội viên", catalog.Quotas.Single(q => q.Code == "ACTIVE_MEMBERS").Unit);
        Assert.Equal("sự kiện/tháng", catalog.Quotas.Single(q => q.Code == "EVENTS_PER_MONTH").Unit);
    }

    [Fact]
    public void Aggregate_RejectsIncompleteDuplicateAndCrossServiceQuotaDeclarations()
    {
        var manifests = ReadEmbeddedManifests();
        Assert.Throws<InvalidOperationException>(() => ServiceCapabilityCatalog.Aggregate(manifests.Skip(1)));
        Assert.Throws<InvalidOperationException>(() => ServiceCapabilityCatalog.Aggregate(manifests.Append(manifests[0])));
        var company = manifests[0];
        var community = manifests[1];
        var duplicateCode = community with { Features = [.. community.Features, company.Features[0]] };
        Assert.Throws<InvalidOperationException>(() => ServiceCapabilityCatalog.Aggregate([company, duplicateCode, .. manifests.Skip(2)]));
        var foreignQuota = community with { Quotas = [company.Quotas[0]] };
        Assert.Throws<InvalidOperationException>(() => ServiceCapabilityCatalog.Aggregate([company with { Quotas = [] }, foreignQuota, .. manifests.Skip(2)]));
        var unnamed = company with { Features = [company.Features[0] with { Name = "" }] };
        Assert.Throws<InvalidOperationException>(() => ServiceCapabilityCatalog.Aggregate([unnamed, .. manifests.Skip(1)]));
    }

    [Fact]
    public void ManifestReader_RejectsWrongOwnerVersionAndUnexpectedFields()
    {
        foreach (var json in new[]
        {
            "{\"schemaVersion\":1,\"serviceCode\":\"ai-service\",\"features\":[],\"quotas\":[]}",
            "{\"schemaVersion\":2,\"serviceCode\":\"company-membership-service\",\"features\":[],\"quotas\":[]}",
            "null"
        })
        {
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
            Assert.Throws<InvalidOperationException>(() => ServiceCapabilityCatalog.Read("company-membership-service", stream));
        }
        using var unknownField = new MemoryStream(Encoding.UTF8.GetBytes("{\"permissions\":[\"ALL\"]}"));
        Assert.Throws<System.Text.Json.JsonException>(() => ServiceCapabilityCatalog.Read("company-membership-service", unknownField));
    }

    private static ServiceCapabilityManifest[] ReadEmbeddedManifests() =>
        new[] { "company-membership-service", "community-event-service", "ai-service", "b2b-networking-service", "insights-audit-service" }
            .Select(owner =>
            {
                using var stream = typeof(ServiceCapabilityCatalog).Assembly.GetManifestResourceStream($"PackageCatalog.{owner}.json")!;
                return ServiceCapabilityCatalog.Read(owner, stream);
            }).ToArray();
}

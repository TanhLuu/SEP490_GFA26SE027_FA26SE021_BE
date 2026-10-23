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
        Assert.Equal(4, catalog.Quotas.Count);
        Assert.Single(catalog.Quotas, q => q.FeatureCode == "AI_ACCESS");
        Assert.Equal("ADVANCED_ANALYTICS", catalog.Quotas.Single(q => q.Code == "AI_ANALYSES_PER_MONTH").FeatureCode);
        Assert.True(catalog.Quotas.Single(q => q.Code == "AI_QUESTIONS_PER_MEMBER_MONTH").Required);
        Assert.True(catalog.Quotas.Single(q => q.Code == "AI_ANALYSES_PER_MONTH").Required);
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
    public void Aggregate_RejectsIncompleteDuplicateAndUnknownFeatureDeclarations()
    {
        var manifests = ReadEmbeddedManifests();
        Assert.Throws<InvalidOperationException>(() => ServiceCapabilityCatalog.Aggregate(manifests.Skip(1)));
        Assert.Throws<InvalidOperationException>(() => ServiceCapabilityCatalog.Aggregate(manifests.Append(manifests[0])));
        var company = manifests[0];
        var community = manifests[1];
        var duplicateCode = community with { Features = [.. community.Features, company.Features[0]] };
        Assert.Throws<InvalidOperationException>(() => ServiceCapabilityCatalog.Aggregate([company, duplicateCode, .. manifests.Skip(2)]));
        var foreignQuota = community with { Quotas = [company.Quotas[0] with { FeatureCode = "UNKNOWN" }] };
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

    [Theory]
    [InlineData(-1,10)]
    [InlineData(1.5,10)]
    [InlineData(10,-1)]
    public void AiAllowancesRejectNegativeAndFractionalValues(double questions,double analyses)
    {
        Assert.Throws<BizConnect.PlatformTenant.Application.Common.ApplicationValidationException>(() =>
            ImplementedCatalog.ValidateConfiguration(Configuration((decimal)questions,(decimal)analyses),DateTimeOffset.UtcNow));
    }
    [Fact] public void AiAllowancesBelongToTheirFeatureAndAllowExplicitZero()
    {
        Assert.False(ImplementedCatalog.RequiresAiModels(["AI_ACCESS", "ADVANCED_ANALYTICS"],
            [(ImplementedCatalog.AiQuestionsPerMemberMonth, 0m), (ImplementedCatalog.AiAnalysesPerMonth, 0m)]));
        Assert.True(ImplementedCatalog.RequiresAiModels(["B2B_NETWORKING"], []));
        Assert.True(ImplementedCatalog.RequiresAiModels(["ADVANCED_ANALYTICS"],
            [(ImplementedCatalog.AiAnalysesPerMonth, 1m)]));
        ImplementedCatalog.ValidateConfiguration(Configuration(0,0),DateTimeOffset.UtcNow);
        var missing = Configuration(1,1) with { Features=[new("AI_ACCESS",[])] };
        Assert.Throws<BizConnect.PlatformTenant.Application.Common.ApplicationValidationException>(() =>
            ImplementedCatalog.ValidateConfiguration(missing,DateTimeOffset.UtcNow));
        ImplementedCatalog.ValidateConfiguration(Configuration(0,0) with { Features=[new("AI_ACCESS",[new(ImplementedCatalog.AiQuestionsPerMemberMonth,0)])] },DateTimeOffset.UtcNow);
        ImplementedCatalog.ValidateConfiguration(Configuration(0,0) with { Features=[new("ADVANCED_ANALYTICS",[new(ImplementedCatalog.AiAnalysesPerMonth,0)])] },DateTimeOffset.UtcNow);
        var misplaced = Configuration(0,0) with { Features=[new("AI_ACCESS",[new(ImplementedCatalog.AiQuestionsPerMemberMonth,0),new(ImplementedCatalog.AiAnalysesPerMonth,1)])] };
        Assert.Throws<BizConnect.PlatformTenant.Application.Common.ApplicationValidationException>(() => ImplementedCatalog.ValidateConfiguration(misplaced,DateTimeOffset.UtcNow));
    }
    private static PlanConfigurationRequest Configuration(decimal questions,decimal analyses) => new(100000,
        BizConnect.PlatformTenant.Domain.Enums.BillingPeriod.MONTHLY,null,null,
        [new("AI_ACCESS",[new(ImplementedCatalog.AiQuestionsPerMemberMonth,questions)]),new("ADVANCED_ANALYTICS",[new(ImplementedCatalog.AiAnalysesPerMonth,analyses)])]);

    private static ServiceCapabilityManifest[] ReadEmbeddedManifests() =>
        new[] { "company-membership-service", "community-event-service", "ai-service", "b2b-networking-service", "insights-audit-service" }
            .Select(owner =>
            {
                using var stream = typeof(ServiceCapabilityCatalog).Assembly.GetManifestResourceStream($"PackageCatalog.{owner}.json")!;
                return ServiceCapabilityCatalog.Read(owner, stream);
            }).ToArray();
}

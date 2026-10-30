using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Tenants;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests;

/// <summary>Packages carry the association's AI capacity share (model admission in the AI service).</summary>
public class PackageAiCapacityTests
{
    [Theory(DisplayName = "PLAN-AI-CAP-TC01: Giới hạn tài nguyên AI của gói nằm trong phạm vi AI Service chấp nhận")]
    [InlineData(ImplementedCatalog.AiConcurrentRequests, 1, true)]
    [InlineData(ImplementedCatalog.AiConcurrentRequests, 16, true)]
    [InlineData(ImplementedCatalog.AiConcurrentRequests, 0, false)]
    [InlineData(ImplementedCatalog.AiConcurrentRequests, 17, false)]
    [InlineData(ImplementedCatalog.AiReservedSlots, 0, true)]
    [InlineData(ImplementedCatalog.AiReservedSlots, 17, false)]
    [InlineData(ImplementedCatalog.AiPriorityWeight, 1, true)]
    [InlineData(ImplementedCatalog.AiPriorityWeight, 10, true)]
    [InlineData(ImplementedCatalog.AiPriorityWeight, 0, false)]
    [InlineData(ImplementedCatalog.AiPriorityWeight, 11, false)]
    [InlineData(ImplementedCatalog.AiAnalysesPerMonth, 100000, true)]
    public void Ai_capacity_quotas_are_bounded(string code, int value, bool valid)
    {
        var error = Record.Exception(() => ImplementedCatalog.ValidateAiLimit(code, value));
        if (valid) Assert.Null(error);
        else Assert.Equal("PLAN_AI_CAPACITY_OUT_OF_RANGE", Assert.IsType<ApplicationValidationException>(error).Code);
    }

    [Fact(DisplayName = "PLAN-AI-CAP-TC02: Gói không đặt tài nguyên AI gửi snapshot như cũ (không có trường rỗng)")]
    public void Unset_capacity_is_omitted_from_the_entitlement()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };
        Assert.Equal("""{"analyses_per_month":30}""", JsonSerializer.Serialize(new PackageAiUsageLimits(30), options));
        Assert.Equal("""{"max_concurrent_requests":4,"reserved_slots":1,"priority_weight":2}""",
            JsonSerializer.Serialize(new PackageAiUsageLimits(null, 4, 1, 2), options));
        Assert.True(new PackageAiUsageLimits(null).IsEmpty);
        Assert.False(new PackageAiUsageLimits(null, PriorityWeight: 3).IsEmpty);
    }
}

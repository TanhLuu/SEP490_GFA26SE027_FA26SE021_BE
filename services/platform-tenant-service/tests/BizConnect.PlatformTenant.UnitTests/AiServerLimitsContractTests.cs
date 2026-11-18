using System.Text.Json;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests;

public sealed class AiServerLimitsContractTests
{
    [Fact]
    public void PreservesDocumentReadingBudgetsThroughTheTypedAdminProxy()
    {
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
        var limits = JsonSerializer.Deserialize<AiServerLimits>("""
            {"chat_output_tokens":384,"summary_output_tokens":768,"matching_output_tokens":512,
            "engagement_output_tokens":512,"planning_output_tokens":384,"clarification_output_tokens":128,
            "context_max_chars":12000,"history_max_chars":3000,"document_read_max_calls":8,
            "document_read_max_chunks":40,"document_read_output_tokens":768,"document_read_max_citations":16,
            "document_workflow_timeout_seconds":180,"dialogue_output_tokens":96}
            """, options)!;
        Assert.Equal(8, limits.DocumentReadMaxCalls);
        Assert.Equal(40, limits.DocumentReadMaxChunks);
        Assert.Equal(180, limits.DocumentWorkflowTimeoutSeconds);
        var publicJson = JsonSerializer.Serialize(limits, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Contains("documentReadMaxCalls", publicJson);
        Assert.DoesNotContain("dialogue", publicJson, StringComparison.OrdinalIgnoreCase);
    }
}

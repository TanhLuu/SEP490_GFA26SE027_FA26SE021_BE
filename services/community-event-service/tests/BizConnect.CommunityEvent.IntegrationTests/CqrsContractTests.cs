using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests;

public sealed class CqrsContractTests
{
    [Fact]
    public async Task OpenApiPreservesPhaseSixContract()
    {
        using var host = new ContentTestHost();
        using var client = host.CreateClient();
        var json = await client.GetStringAsync("/swagger/v1/swagger.json");
        using var document = JsonDocument.Parse(json);
        // Phase 7 is additive. Remove only its explicitly named additions before
        // comparing the entire legacy contract with the original Phase 6 hash.
        var paths = document.RootElement.GetProperty("paths");
        Remove("/api/tenants/{tenantId}/event-planning/proposals", paths);
        Remove("/api/tenants/{tenantId}/event-planning/confirm", paths);
        var schemas = document.RootElement.GetProperty("components").GetProperty("schemas");
        foreach (var name in new[] { "EventPlanningRequest", "EventPlanProposal", "EventPlanAgendaItem", "ConfirmEventPlanProposalRequest" })
            Remove(name, schemas);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json.Replace("\r\n", "\n"))));
        // Captured from the running Phase 6 API before changing controllers/DI.
        Assert.Equal("8DC883C46025AA5EBFF921EA3CC48D0A72A05FF88ABFF01E9B78FDCA44366011", hash);
        void Remove(string name, JsonElement parent)
        {
            var property = $"\"{name}\": {parent.GetProperty(name).GetRawText()}";
            var position = json.IndexOf(property, StringComparison.Ordinal);
            Assert.True(position >= 0);
            var start = json.LastIndexOf('\n', position) + 1;
            var end = position + property.Length;
            // All Phase 7 additions precede an existing property in Swagger order.
            Assert.Equal(',', json[end]);
            end = json.IndexOf('\n', end) + 1;
            json = json.Remove(start, end - start);
        }
    }
}


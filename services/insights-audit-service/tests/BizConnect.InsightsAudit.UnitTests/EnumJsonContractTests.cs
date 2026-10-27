using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.InsightsAudit.Domain;
using Xunit;
namespace BizConnect.InsightsAudit.UnitTests;
public sealed class EnumJsonContractTests
{
    public static IEnumerable<object[]> Values() => new[] {typeof(EngagementJobStatus),typeof(RationaleSource),typeof(ExportJobStatus),typeof(AuditCategory),typeof(AuditActorType),typeof(MetricDimensionType),typeof(InboxStatus)}
        .SelectMany(type => Enum.GetValues(type).Cast<object>().Select(value => new object[]{value}));

    [Theory, MemberData(nameof(Values))]
    public void EnumStringsSurviveApiAndNestedPayloadRoundTrips(object value)
    {
        var options=new JsonSerializerOptions(JsonSerializerDefaults.Web){Converters={new JsonStringEnumConverter(allowIntegerValues:false)}};
        var expected=JsonSerializer.Serialize(value.ToString());
        Assert.Equal(expected,JsonSerializer.Serialize(value,value.GetType(),options));
        // An outer converter cannot repair a number already embedded in a JsonElement.
        var payload=JsonSerializer.SerializeToElement(new{status=value});
        var envelope=JsonSerializer.Serialize(new{payload},options);
        using var json=JsonDocument.Parse(envelope);
        Assert.Equal(value.ToString(),json.RootElement.GetProperty("payload").GetProperty("status").GetString());
        Assert.Equal(value,JsonSerializer.Deserialize(expected,value.GetType(),options));
        Assert.Throws<JsonException>(()=>JsonSerializer.Deserialize("0",value.GetType(),options));
        Assert.Throws<JsonException>(()=>JsonSerializer.Deserialize("\"UNRECOGNIZED\"",value.GetType(),options));
    }
}

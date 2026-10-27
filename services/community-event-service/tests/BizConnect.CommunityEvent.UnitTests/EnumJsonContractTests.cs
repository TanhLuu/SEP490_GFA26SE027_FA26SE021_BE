using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.CommunityEvent.Domain;
using Xunit;
namespace BizConnect.CommunityEvent.UnitTests;
public sealed class EnumJsonContractTests
{
    public static IEnumerable<object[]> Values() => new[] {typeof(ArticleStatus),typeof(ContentVisibility),typeof(ArticleMediaType),typeof(EventStatus),typeof(EventRegistrationStatus),typeof(SurveyStatus),typeof(SurveyAudienceType),typeof(SurveyQuestionType),typeof(VotingSessionStatus),typeof(VotingResultVisibility),typeof(AttendanceMethod),typeof(InboxStatus),typeof(OutboxStatus)}
        .SelectMany(type => Enum.GetValues(type).Cast<object>().Select(value => new object[]{value}));

    [Theory, MemberData(nameof(Values))]
    public void EnumStringsSurviveApiAndNestedPayloadRoundTrips(object value)
    {
        var options=new JsonSerializerOptions(JsonSerializerDefaults.Web){Converters={new JsonStringEnumConverter(allowIntegerValues:false)}};
        var expected=JsonSerializer.Serialize(value.ToString());
        Assert.Equal(expected,JsonSerializer.Serialize(value,value.GetType(),options));
        // An outer converter cannot repair a number already embedded in a JsonElement.
        var payload=JsonSerializer.SerializeToElement(new{status=value});
        var persisted=BizConnect.CommunityEvent.Application.Integration.IntegrationPayload.Serialize(payload);
        var envelope=JsonSerializer.Serialize(new{payload=JsonSerializer.Deserialize<JsonElement>(persisted)},options);
        using var json=JsonDocument.Parse(envelope);
        Assert.Equal(value.ToString(),json.RootElement.GetProperty("payload").GetProperty("status").GetString());
        Assert.Equal(value,JsonSerializer.Deserialize(expected,value.GetType(),options));
        Assert.Throws<JsonException>(()=>JsonSerializer.Deserialize("0",value.GetType(),options));
        Assert.Throws<JsonException>(()=>JsonSerializer.Deserialize("\"UNRECOGNIZED\"",value.GetType(),options));
    }
}

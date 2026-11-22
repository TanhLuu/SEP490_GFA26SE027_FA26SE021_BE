using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;
using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace BizConnect.B2BNetworking.API;

public sealed class MeetingSchemaFilter : ISchemaFilter
{
    public void Apply(OpenApiSchema schema, SchemaFilterContext context)
    {
        if (context.Type.Name is "CreateMeetingInput" or "MeetingView")
        {
            if (schema.Properties.TryGetValue("meetingType", out var type))
                type.Enum = new[] { "ONLINE", "OFFLINE" }.Select(x => (IOpenApiAny)new OpenApiString(x)).ToList();
            if (schema.Properties.TryGetValue("description", out var description)) description.MaxLength = 10000;
            if (schema.Properties.TryGetValue("locationText", out var location)) location.MaxLength = 2000;
            if (schema.Properties.TryGetValue("meetingUrl", out var url)) url.MaxLength = 1000;
            if (schema.Properties.TryGetValue("invitedParticipants", out var participants)) { participants.MinItems = 1; participants.MaxItems = 99; }
        }
        if (context.Type.Name == "MeetingView" && schema.Properties.TryGetValue("status", out var status))
            status.Enum = Enum.GetNames<MeetingStatus>().Select(x => (IOpenApiAny)new OpenApiString(x)).ToList();
        if (context.Type.Name == "MeetingParticipantView" && schema.Properties.TryGetValue("responseStatus", out var response))
            response.Enum = new[] { "PENDING", "ACCEPTED", "DECLINED" }.Select(x => (IOpenApiAny)new OpenApiString(x)).ToList();
        if (context.Type.Name == "MeetingHistoryView" && schema.Properties.TryGetValue("eventType", out var history))
            history.Enum = new[] { "CREATED", "RESCHEDULED", "CONFIRMED", "CANCELLED", "COMPLETED", "DECLINED", "EXPIRED" }.Select(x => (IOpenApiAny)new OpenApiString(x)).ToList();
    }
}


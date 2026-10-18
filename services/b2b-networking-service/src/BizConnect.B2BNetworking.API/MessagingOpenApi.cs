using BizConnect.B2BNetworking.Application.Messaging;
using BizConnect.B2BNetworking.Domain;
using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace BizConnect.B2BNetworking.API;

public sealed class MessagingSchemaFilter(MessagingLimits limits) : ISchemaFilter
{
    public void Apply(OpenApiSchema schema, SchemaFilterContext context)
    {
        if (context.Type.Name is "SendMessageInput" or "MessageView")
        {
            if (schema.Properties.TryGetValue("messageType", out var type))
                type.Enum = (context.Type.Name == "SendMessageInput" ? (IEnumerable<string>)new[] { "TEXT" } : MessagingPolicy.MessageTypes)
                    .Order().Select(x => (IOpenApiAny)new OpenApiString(x)).ToList();
            if (schema.Properties.TryGetValue("content", out var content)) content.MaxLength = limits.MaxContentCharacters;

        }
        if (context.Type.Name == "ConversationView" && schema.Properties.TryGetValue("status", out var status))
            status.Enum = MessagingPolicy.ConversationStatuses.Order().Select(x => (IOpenApiAny)new OpenApiString(x)).ToList();

    }
}

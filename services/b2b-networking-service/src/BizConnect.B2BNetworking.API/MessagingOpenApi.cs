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
                type.Enum = (context.Type.Name == "SendMessageInput" ? (IEnumerable<string>)new[] { "TEXT", "FILE" } : MessagingPolicy.MessageTypes)
                    .Order().Select(x => (IOpenApiAny)new OpenApiString(x)).ToList();
            if (schema.Properties.TryGetValue("content", out var content)) content.MaxLength = limits.MaxContentCharacters;
            if (schema.Properties.TryGetValue("uploadIds", out var uploads))
            { uploads.MaxItems = limits.MaxAttachments; uploads.Description = "Upload IDs only; storage must verify sender ownership, integrity and metadata. Object keys are not accepted."; }
        }
        if (context.Type.Name == "ConversationView" && schema.Properties.TryGetValue("status", out var status))
            status.Enum = MessagingPolicy.ConversationStatuses.Order().Select(x => (IOpenApiAny)new OpenApiString(x)).ToList();
        if (context.Type.Name == "AttachmentAccess")
            schema.Description = "Authorized participant access only; private HTTPS URL with bounded expiry. Unavailable production storage returns 503.";
    }
}

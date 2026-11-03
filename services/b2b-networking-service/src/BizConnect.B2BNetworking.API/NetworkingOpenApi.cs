using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Application.Features.Networking;
using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace BizConnect.B2BNetworking.API;

public sealed class NetworkingSchemaFilter : ISchemaFilter
{
    public void Apply(OpenApiSchema schema, SchemaFilterContext context)
    {
        if (context.Type.Name is "ConnectionRequestInput" or "ConnectionContextView")
            Enum(schema, "sourceType", System.Enum.GetNames<ConnectionSourceType>());
        if (context.Type.Name is "ConnectionView" or "CompanyConnectionView")
            Enum(schema, "status", ConnectionPrivacy.ReadStatuses);
        if (context.Type.Name == "IntroductionView")
        {
            Enum(schema, "status", System.Enum.GetNames<IntroductionStatus>());
            Enum(schema, "introducerType", System.Enum.GetNames<IntroducerType>());
        }
        foreach (var name in new[] { "message", "reason" })
            if (schema.Properties.TryGetValue(name, out var text))
            { text.MaxLength = 4000; text.Description = "Optional descriptive text. Do not include private contact, bank, payment or contract data."; }
        if (context.Type.Name == "ConnectionTransitionInput" && schema.Properties.TryGetValue("expectedVersion", out var version))
        { version.Minimum = 0; version.Description = "Required last-read Connection Version; stale values return 409."; }
        if (context.Type.Name == "InteractionView")
            schema.Description = "Own Company interaction history: introductions, requests, contexts, connection transitions, and meetings.";
    }
    private static void Enum(OpenApiSchema schema, string name, IEnumerable<string> values)
    {
        if (schema.Properties.TryGetValue(name, out var property))
            property.Enum = values.Order().Select(x => (IOpenApiAny)new OpenApiString(x)).ToList();
    }
}


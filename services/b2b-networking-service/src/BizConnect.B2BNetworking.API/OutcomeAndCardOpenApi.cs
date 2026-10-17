using BizConnect.B2BNetworking.Domain;
using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;
namespace BizConnect.B2BNetworking.API;

public sealed class OutcomeAndCardSchemaFilter : ISchemaFilter
{
    public void Apply(OpenApiSchema schema, SchemaFilterContext context)
    {
        if (context.Type.Name is "ReportOutcomeInput" or "OutcomeView")
        {
            if (schema.Properties.TryGetValue("outcomeType", out var type))
                type.Enum = OutcomePolicy.Types.Select(x => (IOpenApiAny)new OpenApiString(x)).ToList();
            if (schema.Properties.TryGetValue("summary", out var summary)) summary.MaxLength = 10000;
        }
        if (context.Type.Name is "RespondToOutcomeInput" or "OutcomeConfirmationView")
        {
            if (schema.Properties.TryGetValue("status", out var status))
                status.Enum = OutcomePolicy.Responses.Select(x => (IOpenApiAny)new OpenApiString(x)).ToList();
            if (schema.Properties.TryGetValue("comment", out var comment)) { comment.MaxLength = 10000; comment.Description = "DISPUTED requires a nonblank comment as an implementation clarity policy."; }
        }
        if (context.Type.Name == "BusinessCardView" && schema.Properties.TryGetValue("status", out var cardStatus))
            cardStatus.Enum = new[] { "ACTIVE", "REVOKED" }.Select(x => (IOpenApiAny)new OpenApiString(x)).ToList();
        if (context.Type.Name is "ResolveBusinessCardInput" or "RequestBusinessCardConnectionInput" or "PersonalBusinessCardView" or "IssuedBusinessCardView")
            if (schema.Properties.TryGetValue("qrToken", out var token))
            {
                token.MaxLength = context.Type.Name == "IssuedBusinessCardView" ? 43 : 2048;
                token.Description = "Opaque share code. Send only in POST body; never place in URL, logs or telemetry.";
            }
    }
}


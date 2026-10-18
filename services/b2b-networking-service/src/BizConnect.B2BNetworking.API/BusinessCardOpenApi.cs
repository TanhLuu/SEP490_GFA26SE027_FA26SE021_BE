using BizConnect.B2BNetworking.Domain;
using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;
namespace BizConnect.B2BNetworking.API;

public sealed class BusinessCardSchemaFilter : ISchemaFilter
{
    public void Apply(OpenApiSchema schema, SchemaFilterContext context)
    {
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


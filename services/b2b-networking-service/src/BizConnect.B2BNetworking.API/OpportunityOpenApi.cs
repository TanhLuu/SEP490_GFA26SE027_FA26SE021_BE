using BizConnect.B2BNetworking.Domain;
using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace BizConnect.B2BNetworking.API;

public sealed class OpportunitySchemaFilter : ISchemaFilter
{
    public void Apply(OpenApiSchema schema, SchemaFilterContext context)
    {
        if (context.Type.Name is "TradeOpportunityInput" or "TradeOpportunityView")
        {
            Enum(schema, "sourceType", TradeOpportunityPolicy.SourceTypes);
            Enum(schema, "visibility", TradeOpportunityPolicy.Visibilities);
            Enum(schema, "status", TradeOpportunityPolicy.Statuses);
            if (schema.Properties.TryGetValue("description", out var description)) description.MaxLength = 20_000;
            if (schema.Properties.TryGetValue("title", out var title)) title.MaxLength = 250;
            if (schema.Properties.TryGetValue("externalPartyName", out var external)) external.MaxLength = 255;
            if (schema.Properties.TryGetValue("requirements", out var requirements))
            { requirements.MaxItems = 100; requirements.Description = "Human-review criteria; exact duplicates normalize. Never executed as rules."; }
        }
        if (context.Type.Name is "RequirementInput" or "RequirementView")
        {
            Enum(schema, "requirementType", TradeOpportunityPolicy.RequirementTypes);
            if (schema.Properties.TryGetValue("requirementText", out var text)) text.MaxLength = 10_000;
        }
        if (context.Type.Name is "SavedOpportunityInput" or "SavedOpportunityView")
        {
            Enum(schema, "objectType", TradeOpportunityPolicy.SavedObjectTypes);
            schema.Description = "Bookmark only; underlying current visibility is required. This does not express interest.";
        }
        if (context.Type.Name == "InvitationView")
            Enum(schema, "status", new[] { "PENDING", "ACCEPTED", "DECLINED", "EXPIRED", "CANCELLED" });
    }
    private static void Enum(OpenApiSchema schema, string property, IEnumerable<string> values)
    {
        if (schema.Properties.TryGetValue(property, out var field))
            field.Enum = values.Order().Select(x => (IOpenApiAny)new OpenApiString(x)).ToList();
    }
}

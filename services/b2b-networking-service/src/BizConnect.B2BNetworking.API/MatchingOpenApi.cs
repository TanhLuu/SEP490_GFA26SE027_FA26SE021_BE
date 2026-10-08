using BizConnect.B2BNetworking.Application.Matching;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;
namespace BizConnect.B2BNetworking.API;

public sealed class MatchingSchemaFilter(MatchingLimits limits) : ISchemaFilter
{
    public void Apply(OpenApiSchema schema, SchemaFilterContext context)
    {
        if (context.Type.Name is "NeedRecommendationsInput" or "OpportunityRecommendationsInput")
        {
            schema.AdditionalPropertiesAllowed = false;
            if (schema.Properties.TryGetValue("topK", out var k)) { k.Minimum = 1; k.Maximum = limits.MaxTopK; k.Description = $"Defaults to {limits.DefaultTopK}; configurable implementation guard."; }
            if (context.Type.Name == "NeedRecommendationsInput") schema.Required.Add("tenantId");
        }
        if (context.Type.Name == "CompanyRecommendationView" && schema.Properties.TryGetValue("lexicalScore", out var score))
            score.Description = "Deterministic lexical relevance from AI Service; not probability, confidence or business success.";
        if (context.Type.Name == "RecommendationsView")
            schema.Description = "Advisory ranked, revalidated local Company context. Explanation transport is deferred; no automatic business actions.";
    }
}
public sealed class MatchingOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        if (context.MethodInfo.DeclaringType?.Name != "MatchingController") return;
        operation.Description = "Need: matching Company owner, ACTIVE/effective non-private subject in explicit active-member Tenant scope. " +
            "Opportunity: authorized Association manager in exact Tenant, OPEN/effective subject. " +
            "Deterministic lexical rank, no local ranking, automatic Connection/Introduction/invitation or global scope. " +
            "Explanation generation is deferred. Production matching contract/service authentication/candidate sync unavailable: controlled 503.";
        operation.Responses.TryAdd("503", new OpenApiResponse { Description = "AI matching contract/transport or required Association permission unavailable." });
        operation.Responses.TryAdd("504", new OpenApiResponse { Description = "Bounded AI call timed out; no automatic retry." });
    }
}


using BizConnect.B2BNetworking.Application.Features.Matching;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace BizConnect.B2BNetworking.API;

public sealed class MatchingSchemaFilter(MatchingLimits limits) : ISchemaFilter
{
    public void Apply(OpenApiSchema schema, SchemaFilterContext context)
    {
        if (context.Type.Name == "NeedRecommendationsInput")
        {
            schema.AdditionalPropertiesAllowed = false;
            if (schema.Properties.TryGetValue("topK", out var k)) { k.Minimum = 1; k.Maximum = limits.MaxTopK; k.Description = $"Defaults to {limits.DefaultTopK}; configurable implementation guard."; }
            if (context.Type.Name == "NeedRecommendationsInput") schema.Required.Add("tenantId");
        }
        if (context.Type.Name is "CompanyRecommendationView" or "StoredCompanyRecommendationView" && schema.Properties.TryGetValue("lexicalScore", out var score))
            score.Description = "Advisory relevance from AI Service; scoreKind identifies LEXICAL_FTS or EMBEDDING_COSINE. The compatibility field name lexicalScore is retained; neither kind is a probability or business success.";
        if (context.Type.Name == "RecommendationsView")
            schema.Description = "Advisory ranked, revalidated local Company context. Explanation uses a separate authorized POST; no automatic business actions.";
        if (context.Type.Name == "StoredRecommendationsView")
            schema.Description = "Latest stored list, kept current in the background. status: READY | PENDING (first list not generated yet). " +
                "refreshing: a newer list is being computed. lastErrorCode: why the latest refresh failed (the previous list is still shown). " +
                "Items are re-checked against current membership/visibility/blocking/dismissal; rank is 1..n by stored relevance score.";
        if (context.Type.Name == "StoredCompanyRecommendationView" && schema.Properties.TryGetValue("firstRecommendedAt", out var first))
            first.Description = "When this partner was first recommended for the need; use it to highlight new suggestions.";
        if (context.Type.Name == "TradeCondition")
            schema.Description = "code: PRICE | QUANTITY | MIN_ORDER (only when the selling post states a minimum) | TIME. status: MET | NOT_MET | UNKNOWN, " +
                "judged for the post owner (a buyer: is the need covered; a seller: is the whole offer taken). Units convert through packaging and " +
                "standard catalog conversions; incomparable values are UNKNOWN. A lot price (TOTAL) is never split into a unit price.";
        if (context.Type.Name == "SupplyPlanView")
            schema.Description = $"Advisory plan over the {limits.SupplyPlanCandidates} most relevant valid items. mode: BUYER_SOURCING (BUY post) | SELLER_DISTRIBUTION (SELL post). " +
                "status: NOT_APPLICABLE (reason: MISSING_QUANTITY | MISSING_UNIT | LOT_PRICE | NO_COMPARABLE_PARTNER) | SINGLE_PARTNER | COMBINED | PARTIAL. " +
                "Quantities and prices are in the post owner's unit; notes are complete Vietnamese sentences. Nothing is ordered, reserved or sent.";
    }
}
public sealed class MatchingOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        if (context.MethodInfo.DeclaringType?.Name != "MatchingController") return;
        operation.Description = "Need: matching Company owner, ACTIVE/effective non-private subject in explicit active-member Tenant scope. " +
            "Lexical or package-authorized semantic embedding rank from the AI Service over the association's eligible members; no automatic connection or consent. " +
            "GET returns the stored list (no AI call); POST recomputes now and stores it. The /explanation POST returns a current, authorized model explanation. " +
            "AI matching not configured/unavailable: controlled 503.";
        operation.Responses.TryAdd("503", new OpenApiResponse { Description = "AI matching contract/transport or required membership package unavailable." });
        operation.Responses.TryAdd("504", new OpenApiResponse { Description = "Bounded AI call timed out; no automatic retry." });
    }
}


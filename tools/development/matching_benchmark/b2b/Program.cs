// Runs B2B's own matching code on benchmark cases written by run.py. No database, network or service is involved.
//   project  <cases.json> <out.json>                  projected AI texts, trade conditions, basic ranking
//   evaluate <cases.json> <rankings.json> <out.json>  response validation (order, conditions, supply plan) of AI rankings
using System.Text.Json;
using System.Text.Json.Nodes;
using BizConnect.B2BNetworking.Application.Features.Matching;
using BizConnect.B2BNetworking.Domain.Entities;

var cases = JsonNode.Parse(File.ReadAllText(args[1]))!;
var units = new Dictionary<Guid, MatchingUnit>();
var unitIds = new Dictionary<string, Guid>();
foreach (var (name, node) in cases["units"]!.AsObject())
    unitIds[name] = Guid.Parse((string)node!["id"]!);
foreach (var (name, node) in cases["units"]!.AsObject())
    units[unitIds[name]] = new(unitIds[name], name, node!["base"] is { } b ? unitIds[(string)b!] : null, (decimal?)node["factor"]);
var tenant = Guid.Parse((string)cases["tenant_id"]!);

Guid? Unit(JsonNode post, string key) => post[key] is { } name ? unitIds[(string)name!] : null;
DateTimeOffset? Date(JsonNode post, string key) => post[key] is { } d ? DateTimeOffset.Parse((string)d! + "T00:00:00+07:00") : null;
BusinessNeedTradeDetails Trade(JsonNode p) => new((decimal?)p["price"], (string?)p["basis"] ?? "TOTAL", (decimal?)p["qty"], Unit(p, "unit"),
    (string?)p["location"], Date(p, "start"), Date(p, "end"), (string?)p["spec"], (decimal?)p["moq"], (decimal?)p["pack_qty"], Unit(p, "pack_unit"));
MatchingSubject Subject(JsonNode s)
{
    var p = s["post"]!;
    return new("NEED", Guid.Parse((string)p["post_id"]!), (string)p["title"]!, (string?)p["description"] ?? "", (string)p["direction"]!, 1,
        Trade(p), (string?)p["unit"], (string?)p["pack_unit"], (string?)p["cat"], (string?)p["cat_name"], (string?)p["parent_name"], (string?)p["parent"]);
}
MatchingPost Post(JsonNode p) => new(Guid.Parse((string)p["post_id"]!), (string)p["direction"]!, (string)p["title"]!, (string?)p["description"] ?? "",
    Trade(p), (string?)p["unit"], 1, (string?)p["pack_unit"], (string?)p["cat"], (string?)p["cat_name"], (string?)p["parent_name"], (string?)p["parent"]);
MatchingCompany Company(JsonNode p) => new(Guid.Parse((string)p["company_id"]!), (string)p["id"]!, "", 1, [], [Post(p)]);
JsonArray Conditions(IEnumerable<TradeCondition> conditions) =>
    new(conditions.Select(c => (JsonNode)new JsonObject { ["code"] = c.Code, ["status"] = c.Status, ["detail"] = c.Detail }).ToArray());
MatchingContext Context(JsonNode s, MatchingSubject subject) =>
    new(tenant, subject, 20, s["candidates"]!.AsArray().Select(c => Company(c!)).ToArray(), Units: units);

var output = new JsonObject();
if (args[0] == "project")
{
    foreach (var s in cases["subjects"]!.AsArray())
    {
        var subject = Subject(s!);
        var context = Context(s!, subject);
        var candidates = new JsonObject();
        foreach (var c in s!["candidates"]!.AsArray())
        {
            var post = Post(c!);
            candidates[(string)c!["id"]!] = new JsonObject
            {
                ["text"] = MatchingText.Post(post),
                ["conditions"] = Conditions(TradeConditions.Evaluate(subject.Classification, subject.Trade, subject.UnitName, post, units, subject.Title)),
            };
        }
        var byCompany = context.Candidates.ToDictionary(x => x.CompanyId, x => x.DisplayName);
        output[(string)s["key"]!] = new JsonObject
        {
            ["query"] = MatchingText.Query(subject),
            ["meaningful"] = MatchingText.Meaningful(subject),
            ["candidates"] = candidates,
            ["basic"] = new JsonArray(BasicMatching.Rank(context).Items.Select(x =>
                (JsonNode)new JsonObject { ["id"] = byCompany[x.CompanyId], ["rank"] = x.Rank, ["score"] = x.LexicalScore }).ToArray()),
        };
    }
}
else if (args[0] == "evaluate")
{
    var rankings = JsonNode.Parse(File.ReadAllText(args[2]))!;
    foreach (var s in cases["subjects"]!.AsArray())
    {
        var key = (string)s!["key"]!;
        var subject = Subject(s);
        var context = Context(s, subject);
        var posts = s["candidates"]!.AsArray().ToDictionary(c => (string)c!["id"]!, c => c!);
        var byCompany = context.Candidates.ToDictionary(x => x.CompanyId, x => x.DisplayName);
        var modes = new JsonObject();
        foreach (var (mode, ranking) in rankings[key]!.AsObject())
        {
            var items = ranking!.AsArray().Take(context.TopK).Select(r =>
            {
                var post = posts[(string)r!["id"]!];
                return new AiCompanyRecommendation(Guid.Parse((string)post["company_id"]!), (int)r["rank"]!, (double)r["score"]!,
                    ScoreKind: "EMBEDDING_COSINE", MatchedPostId: Guid.Parse((string)post["post_id"]!), MatchedPostVersion: 1);
            }).ToArray();
            var view = MatchingResponseValidation.Validate(context, context, new AiMatchingResult(tenant, "NEED", subject.SubjectId, items), 10);
            modes[mode] = new JsonObject
            {
                ["items"] = new JsonArray(view.Items.Select(x => (JsonNode)new JsonObject
                {
                    ["id"] = byCompany[x.CompanyId], ["rank"] = x.Rank, ["score"] = x.LexicalScore,
                    ["conditions"] = Conditions(x.Conditions ?? []),
                }).ToArray()),
                ["supply_plan"] = view.SupplyPlan is null ? null : JsonSerializer.SerializeToNode(view.SupplyPlan),
            };
        }
        output[key] = modes;
    }
}
else throw new ArgumentException("Mode must be project or evaluate.");
File.WriteAllText(args[^1], output.ToJsonString(new JsonSerializerOptions
{
    WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
}));

using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;
using MediatR;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.EvaluateEngagementFlags;

public sealed class EvaluateEngagementFlagsCommandHandler(IInsightsPackagePolicy policy, IEngagementTenantMembers roster,
    IEngagementAssessmentFacts facts, IEngagementClassifier classifier, IEngagementFlagStore flags, IEngagementAlerts alerts,
    TimeProvider clock, IEngagementTenantSettingsStore? settings = null, EngagementEvaluationOptions? options = null)
    : IRequestHandler<EvaluateEngagementFlagsCommand, EngagementEvaluationResult>
{
    private sealed record Observed(EngagementMember Member, string? Name, MemberSignals Signals, FlagFeatures Features,
        (EngagementClassification Classification, string Reason)? Decision, DateTimeOffset WindowStart, DateTimeOffset WindowEnd);

    public async Task<EngagementEvaluationResult> Handle(EvaluateEngagementFlagsCommand request, CancellationToken ct)
    {
        var tenant = request.TenantId;
        await policy.RequireAsync(tenant, "ADVANCED_ANALYTICS", ct);
        var members = await roster.InTenantAsync(tenant, ct);
        var now = clock.GetUtcNow();
        // Each member costs two owner reads of three services: a few members are read at once (bounded, so the owner
        // services are never flooded), and the results keep roster order so the run stays deterministic.
        var reads = new Observed?[members.Count];
        await Parallel.ForEachAsync(Enumerable.Range(0, members.Count),
            new ParallelOptions { MaxDegreeOfParallelism = (options ?? EngagementEvaluationOptions.Sequential).MaxParallelReads, CancellationToken = ct },
            async (index, token) =>
            {
                var member = members[index];
                // One member's unavailable source skips that member only; its previous flag stays visible.
                try
                {
                    var current = await facts.ReadAsync(tenant, member.CompanyId, false, Guid.NewGuid(), token);
                    var previous = await facts.ReadAsync(tenant, member.CompanyId, false, Guid.NewGuid(), token, current.WindowStart);
                    var (signals, features) = EngagementSignals.From(current, previous, now);
                    reads[index] = new(member, current.CompanyName, signals, features, EngagementFlagRules.Decided(signals),
                        current.WindowStart, current.WindowEnd);
                }
                catch (InsightsFailure) { }
            });
        // Every member is compared with the association's average member of this run, kept with its flag.
        var association = AssociationAverages.From(reads.OfType<Observed>().Select(o => o.Signals));
        var observed = reads.OfType<Observed>().Select(o => o with { Features = o.Features with { Association = association } }).ToList();
        var skipped = members.Where((_, index) => reads[index] is null).Select(m => m.CompanyId).ToHashSet();
        DateTimeOffset start = now.AddDays(-30), end = now;
        if (observed.Count > 0) (start, end) = (observed[^1].WindowStart, observed[^1].WindowEnd);
        ReportingRules.Require(members.Count == 0 || observed.Count > 0, "SOURCE_UNAVAILABLE", InsightsFailureKind.Unavailable);

        var threshold = (settings is null ? null : await settings.FindAsync(tenant, ct))?.Threshold is { } own ? (double)own : (double?)null;
        var classified = new Dictionary<Guid, ClassifiedMember>();
        EngagementModelView? model = null;
        var collectingOnly = false;
        try
        {
            foreach (var chunk in observed.Where(o => o.Decision is null).Select(o => o.Signals).Chunk(EngagementFlagRules.MaxMembersPerClassification))
            {
                var batch = await classifier.ClassifyAsync(tenant, chunk, threshold, association, ct);
                model = batch.Model;
                foreach (var member in batch.Members) classified[member.CompanyId] = member;
            }
        }
        catch (InsightsFailure failure) when (failure.Code == "AI_MODEL_NOT_READY")
        {
            // Keep collecting real observations before a qualified model exists; never manufacture a prediction.
            collectingOnly = true; model = null; classified.Clear();
        }

        var period = EngagementFlagRules.PeriodDate(now);
        var evaluationId = Guid.NewGuid();
        var rows = new List<(MemberEngagementFlag Flag, string? Name)>();
        foreach (var item in observed)
        {
            classified.TryGetValue(item.Member.CompanyId, out var result);
            if (EngagementFlagRow.Outcome(item.Decision, result, collectingOnly, item.Features) is not { } outcome)
            {
                skipped.Add(item.Member.CompanyId);
                continue;
            }
            rows.Add((EngagementFlagRow.Create(evaluationId, item.Member with { TenantId = tenant }, now, item.Features, outcome), item.Name));
        }
        var evaluation = new EngagementEvaluation
        {
            EvaluationId = evaluationId, TenantId = tenant, PeriodDate = period, EvaluatedAt = now, WindowStart = start, WindowEnd = end,
            ModelVersion = model?.ModelVersion, Algorithm = model?.Algorithm, ModelJson = model is null ? null : EngagementFlagJson.Write(model),
            Members = members.Count, Skipped = skipped.Count,
            NeedsAttention = rows.Count(r => r.Flag.Classification == EngagementClassification.NEEDS_ATTENTION),
            InsufficientData = rows.Count(r => r.Flag.Classification == EngagementClassification.INSUFFICIENT_DATA)
        };

        var before = await flags.LatestAsync(tenant, members.Select(m => m.CompanyId).ToArray(), ct);
        await flags.SaveAsync(evaluation, rows.Select(r => r.Flag).ToArray(), skipped, ct);
        var newly = rows.Where(r => EngagementFlagRules.NewlyNeedsAttention(before.GetValueOrDefault(r.Flag.CompanyId)?.Classification, r.Flag.Classification)).ToArray();
        if (newly.Length > 0)
        {
            // The flags are already saved: a failed alert is not retried, the page still lists the members.
            try
            {
                await alerts.NotifyAsync(tenant, period, newly.Select(r => r.Name).OfType<string>().Take(3).ToArray(), newly.Length, ct);
                await flags.MarkAlertedAsync(newly.Select(r => r.Flag.FlagId).ToArray(), clock.GetUtcNow(), ct);
            }
            catch (InsightsFailure) { }
        }
        return new(tenant, now, members.Count, evaluation.NeedsAttention, evaluation.InsufficientData, skipped.Count, newly.Length, model?.ModelVersion);
    }
}

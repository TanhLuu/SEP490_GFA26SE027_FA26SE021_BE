using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;
using MediatR;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.EvaluateEngagementFlags;

public sealed class EvaluateEngagementFlagsCommandHandler(IInsightsPackagePolicy policy, IEngagementTenantMembers roster,
    IEngagementAssessmentFacts facts, IEngagementClassifier classifier, IEngagementFlagStore flags, IEngagementAlerts alerts,
    TimeProvider clock, IEngagementTenantSettingsStore? settings = null) : IRequestHandler<EvaluateEngagementFlagsCommand, EngagementEvaluationResult>
{
    private sealed record Observed(EngagementMember Member, string? Name, MemberSignals Signals, FlagFeatures Features,
        (EngagementClassification Classification, string Reason)? Decision);

    public async Task<EngagementEvaluationResult> Handle(EvaluateEngagementFlagsCommand request, CancellationToken ct)
    {
        var tenant = request.TenantId;
        await policy.RequireAsync(tenant, "ADVANCED_ANALYTICS", ct);
        var members = await roster.InTenantAsync(tenant, ct);
        var now = clock.GetUtcNow();
        var observed = new List<Observed>();
        DateTimeOffset start = now.AddDays(-30), end = now;
        var skipped = new HashSet<Guid>();
        foreach (var member in members)
        {
            // One member's unavailable source skips that member only; its previous flag stays visible.
            try
            {
                var current = await facts.ReadAsync(tenant, member.CompanyId, false, Guid.NewGuid(), ct);
                var previous = await facts.ReadAsync(tenant, member.CompanyId, false, Guid.NewGuid(), ct, current.WindowStart);
                var (signals, features) = EngagementSignals.From(current, previous, now);
                (start, end) = (current.WindowStart, current.WindowEnd);
                observed.Add(new(member, current.CompanyName, signals, features, EngagementFlagRules.Decided(signals)));
            }
            catch (InsightsFailure) { skipped.Add(member.CompanyId); }
        }
        ReportingRules.Require(members.Count == 0 || observed.Count > 0, "SOURCE_UNAVAILABLE", InsightsFailureKind.Unavailable);

        var threshold = (settings is null ? null : await settings.FindAsync(tenant, ct))?.Threshold is { } own ? (double)own : (double?)null;
        var classified = new Dictionary<Guid, ClassifiedMember>();
        EngagementModelView? model = null;
        var collectingOnly = false;
        try
        {
            foreach (var chunk in observed.Where(o => o.Decision is null).Select(o => o.Signals).Chunk(EngagementFlagRules.MaxMembersPerClassification))
            {
                var batch = await classifier.ClassifyAsync(tenant, chunk, threshold, ct);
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
            EngagementClassification classification; double? probability; IReadOnlyList<FlagReason> reasons;
            if (item.Decision is { } decision)
                (classification, probability, reasons) = (decision.Classification, null, [EngagementFlagText.Decided(decision.Reason)]);
            else if (classified.TryGetValue(item.Member.CompanyId, out var result))
                (classification, probability, reasons) = (result.Classification, result.Probability,
                    result.Reasons.Select(r => EngagementFlagText.Reason(r, item.Features)).OfType<FlagReason>().ToArray());
            else if (collectingOnly)
                (classification, probability, reasons) = (EngagementClassification.INSUFFICIENT_DATA, null,
                    [new FlagReason("MODEL_NOT_READY", "NONE", "Đã ghi nhận số liệu; chưa có mô hình đủ điều kiện để phân loại.")]);
            else { skipped.Add(item.Member.CompanyId); continue; }
            rows.Add((new MemberEngagementFlag
            {
                FlagId = Guid.NewGuid(), EvaluationId = evaluationId, TenantId = tenant, CompanyId = item.Member.CompanyId,
                MembershipId = item.Member.MembershipId, PeriodDate = period, Classification = classification,
                Probability = probability is { } p ? Math.Round((decimal)p, 4) : null, EvaluatedAt = now,
                FeaturesJson = EngagementFlagJson.Write(item.Features), ReasonsJson = EngagementFlagJson.Write(reasons)
            }, item.Name));
        }
        var evaluation = new EngagementEvaluation
        {
            EvaluationId = evaluationId, TenantId = tenant, PeriodDate = period, EvaluatedAt = now, WindowStart = start, WindowEnd = end,
            ModelVersion = model?.ModelVersion, Algorithm = model?.Algorithm, ModelJson = model is null ? null : EngagementFlagJson.Write(model),
            Members = members.Count, Skipped = skipped.Count,
            NeedsAttention = rows.Count(r => r.Flag.Classification == EngagementClassification.NEEDS_ATTENTION),
            InsufficientData = rows.Count(r => r.Flag.Classification == EngagementClassification.INSUFFICIENT_DATA)
        };

        var before = await flags.LatestAsync(tenant, ct);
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

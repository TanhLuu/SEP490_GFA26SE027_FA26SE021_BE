using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Security;

public interface ICommunityPackagePolicy
{
    Task RequireAsync(Guid tenant, string code, CancellationToken ct);
    Task RequireOperationalAsync(Guid tenant, CancellationToken ct);
}
public sealed class UnavailablePackagePolicy : ICommunityPackagePolicy
{
    public Task RequireOperationalAsync(Guid tenant, CancellationToken ct) => throw new ExternalDependencyUnavailableException();
    public Task RequireAsync(Guid tenant, string code, CancellationToken ct) => throw new ExternalDependencyUnavailableException();
}

// All tenant CQRS entry points share the gate, including read/detail and offline check-in.
// Private financial reconciliation is deliberately independent of optional feature access.
public sealed class PackageAccessBehavior<TRequest, TResponse>(ICurrentActor actor, ICommunityPackagePolicy policy)
    : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        var type = typeof(TRequest);
        var ns = type.Namespace ?? "";
        if (ns.Contains(".HandleEventFee", StringComparison.Ordinal)) return await next();
        var planning = ns.Contains(".EventPlanning.", StringComparison.Ordinal);
        var code = planning || ns.Contains(".Events", StringComparison.Ordinal) || ns.Contains(".CheckIn", StringComparison.Ordinal)
            ? "EVENT_CREATION" : ns.Contains(".Surveys", StringComparison.Ordinal) ? "SURVEYS" : null;
        if (code is null) return await next();
        var tenant = type.GetProperty("Tenant")?.GetValue(request) as Guid?
            ?? type.GetProperty("TenantId")?.GetValue(request) as Guid?;
        if (!actor.IsAuthenticated || actor.AccountId is null) throw new UnauthenticatedException();
        if (tenant is null || tenant == Guid.Empty || actor.TenantId != tenant) throw new ForbiddenException();
        var surveyRead = ns.Contains(".Surveys.Queries.", StringComparison.Ordinal) &&
            type.Name is "GetSurveysQuery" or "GetSurveyQuery" or "GetSurveyResultsQuery" or "GetSurveyTextAnswersQuery";
        surveyRead = surveyRead || request is BizConnect.CommunityEvent.Application.Surveys.Queries.GetAvailableSurveys.GetAvailableSurveysQuery { View: "submitted" };
        if (!surveyRead) await policy.RequireAsync(tenant.Value, code, ct);
        if (planning) await policy.RequireAsync(tenant.Value, "AI_ACCESS", ct);
        return await next();
    }
}

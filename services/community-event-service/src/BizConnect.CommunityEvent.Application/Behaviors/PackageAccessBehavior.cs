using BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetAvailableSurveys;
using BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurvey;
using BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurveyResults;
using BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurveys;
using BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurveyTextAnswers;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Behaviors;
// All tenant CQRS entry points share the gate, including read/detail.
// Private financial reconciliation is deliberately independent of optional feature access.
public sealed class PackageAccessBehavior<TRequest, TResponse>(ICurrentActor actor, ICommunityPackagePolicy policy, InactiveAssociationAccess? inactive = null) : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        // Internal maintenance and reusable sub-operations retain their caller's authorization/gate boundary.
        if (request is BizConnect.CommunityEvent.Application.Abstractions.Messaging.IInternalCommunityRequest)
            return await next();
        var type = typeof(TRequest);
        var ns = type.Namespace ?? "";
        if (ns.Contains(".HandleEventFee", StringComparison.Ordinal))
            return await next();
        var code = ns.Contains(".Events", StringComparison.Ordinal) || ns.Contains(".CheckIn", StringComparison.Ordinal) ? "EVENT_CREATION" : ns.Contains(".Surveys", StringComparison.Ordinal) ? "SURVEYS" : null;
        if (code is null)
            return await next();
        var tenant = type.GetProperty("Tenant")?.GetValue(request) as Guid? ?? type.GetProperty("TenantId")?.GetValue(request) as Guid? ;
        if (!actor.IsAuthenticated || actor.AccountId is null)
            throw new UnauthenticatedException();
        if (tenant is null || tenant == Guid.Empty || actor.TenantId != tenant)
            throw new ForbiddenException();
        if (actor.Role is "ASSOCIATION_ADMIN" or "CUSTOM"
            && request is BizConnect.CommunityEvent.Application.Abstractions.Messaging.IQuery<TResponse>
            && await policy.TenantStatusAsync(tenant.Value, ct) == "SUSPENDED")
            return await next();
        if (actor.Role == "ASSOCIATION_ADMIN"
            && request is BizConnect.CommunityEvent.Application.Abstractions.Messaging.IAllowedWhileSuspended
            && await policy.TenantStatusAsync(tenant.Value, ct) == "SUSPENDED")
            return await next();
        // The package may have ended with the suspension; the handler limits the answer to the caller's own registration.
        if (inactive is { OwnRegistrationOnly: true } && request is BizConnect.CommunityEvent.Application.Abstractions.Messaging.IOwnRegistrationRead)
            return await next();
        var surveyRead = ns.Contains(".Surveys.Queries.", StringComparison.Ordinal) && type.Name is "GetSurveysQuery" or "GetSurveyQuery" or "GetSurveyResultsQuery" or "GetSurveyTextAnswersQuery" or "GetSurveyResponsesQuery";
        surveyRead = surveyRead || request is BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetAvailableSurveys.GetAvailableSurveysQuery { View: "submitted" };
        if (!surveyRead)
            await policy.RequireAsync(tenant.Value, code, ct);
        return await next();
    }
}

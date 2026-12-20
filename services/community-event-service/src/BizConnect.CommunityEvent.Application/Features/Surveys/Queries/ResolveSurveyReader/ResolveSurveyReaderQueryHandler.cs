using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Surveys;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Surveys.Queries.ResolveSurveyReader;
public sealed class ResolveSurveyReaderQueryHandler(ICurrentActor actor, IContentMembershipBoundary membership) : IRequestHandler<ResolveSurveyReaderQuery, ContentReaderContext>
{
    public async Task<ContentReaderContext> Handle(ResolveSurveyReaderQuery request, CancellationToken ct)
    {
        var tenantId = request.TenantId;
        SurveyWorkflowRules.EnsureParticipant(actor, tenantId);
        var context = await membership.ResolveReaderAsync(tenantId, actor.AccountId!.Value, actor.CompanyId, ct);
        if (context is null || context.TenantId != tenantId || context.AccountId != actor.AccountId || context.CompanyId != actor.CompanyId || context.MembershipPackageIds is null || context.MembershipPackageIds.Count > 1000)
            throw new ExternalDependencyUnavailableException();
        if (!context.CompanyUsable)
            throw new ForbiddenException(SurveyCodes.CompanyUnavailable);
        if (!context.ActiveMembership)
            throw new ForbiddenException(SurveyCodes.MembershipRequired);
        return context;
    }
}

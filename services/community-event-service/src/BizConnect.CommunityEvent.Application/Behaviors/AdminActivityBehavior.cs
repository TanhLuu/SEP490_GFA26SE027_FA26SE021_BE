using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.AssociationObligations.Commands.CancelEventForAssociation;
using BizConnect.CommunityEvent.Application.Features.AssociationObligations.Commands.RecordRefundForAssociation;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.ArchiveArticle;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.DeleteArticle;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.DuplicateArticle;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.PublishArticle;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.RestoreArticle;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.RecordEventFeeRefund;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.RevokeEventFeeRefund;
using BizConnect.CommunityEvent.Application.Features.CheckIn.Commands.RevokeManualCheckIn;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Behaviors;

/// <summary>One administrative change for the audit log of an association.</summary>
public sealed record AdminActivityEntry(string Action, string ResourceType, Guid? ResourceId, Guid TenantId);

/// <summary>The association news and event commands recorded in the audit log once they succeed.</summary>
public static class AdminActivityRules
{
    public static AdminActivityEntry? Describe(object request, object? response) => request switch
    {
        PublishArticleCommand c => new("Article_PUBLISHED", "Article", c.Id, c.TenantId),
        ArchiveArticleCommand c => new("Article_ARCHIVED", "Article", c.Id, c.TenantId),
        RestoreArticleCommand c => new("Article_RESTORED", "Article", c.ArticleId, c.Tenant),
        DeleteArticleCommand c => new("Article_DELETED", "Article", c.ArticleId, c.Tenant),
        DuplicateArticleCommand c => new("Article_DUPLICATED", "Article", (response as ArticleResponse)?.ArticleId ?? c.ArticleId, c.TenantId),
        RecordEventFeeRefundCommand c => new("EventFeeRefund_RECORDED", "EventRegistration", c.RegistrationId, c.TenantId),
        RevokeEventFeeRefundCommand c => new("EventFeeRefund_REVOKED", "EventRegistration", c.RegistrationId, c.TenantId),
        RevokeManualCheckInCommand c => new("Attendance_REVOKED", "EventRegistration", c.RegistrationId, c.TenantId),
        CancelEventForAssociationCommand c => new("Event_CANCELLED_BY_PLATFORM", "Event", c.EventId, c.TenantId),
        RecordRefundForAssociationCommand c => new("EventFeeRefund_RECORDED_BY_PLATFORM", "EventRegistration", c.RegistrationId, c.TenantId),
        _ => null
    };
}

/// <summary>Records a successful administrative command; a failed one throws before it is recorded.</summary>
public sealed class AdminActivityBehavior<TRequest, TResponse>(IAdminActivityLog log) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var response = await next();
        if (AdminActivityRules.Describe(request, response) is { } entry)
            await log.RecordAsync(entry.Action, entry.ResourceType, entry.ResourceId, entry.TenantId, cancellationToken);
        return response;
    }
}

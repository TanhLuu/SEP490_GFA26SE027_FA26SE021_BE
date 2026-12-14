namespace BizConnect.CommunityEvent.Application.Common;

/// <summary>Why the organizer cancels or ends something early; required once members can see it.</summary>
public sealed record LifecycleReasonRequest(string? Reason);

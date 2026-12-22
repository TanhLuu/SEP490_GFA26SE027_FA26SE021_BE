namespace BizConnect.CommunityEvent.API.Security;
/// <summary>An Association Admin change that stays available while the association is suspended;
/// its command implements <see cref="Application.Abstractions.Messaging.IAllowedWhileSuspended"/>.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class AllowWhileSuspendedAttribute : Attribute;

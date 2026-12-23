namespace BizConnect.CommunityEvent.API.Security;
/// <summary>A read a member keeps while the association is suspended or closed, limited to its own registration;
/// its query implements <see cref="Application.Abstractions.Messaging.IOwnRegistrationRead"/>.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class AllowOwnRegistrationReadAttribute : Attribute;

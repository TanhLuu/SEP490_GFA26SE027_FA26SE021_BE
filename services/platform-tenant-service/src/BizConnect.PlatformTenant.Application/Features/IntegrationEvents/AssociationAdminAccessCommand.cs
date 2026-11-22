namespace BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
public sealed record AssociationAdminAccessCommand(Guid CommandId, Guid AccountId, Guid TenantId, long LifecycleVersion = 1);

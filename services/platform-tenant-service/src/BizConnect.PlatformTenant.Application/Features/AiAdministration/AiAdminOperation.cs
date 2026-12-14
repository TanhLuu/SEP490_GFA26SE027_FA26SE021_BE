namespace BizConnect.PlatformTenant.Application.Features.AiAdministration;
public enum AiAdminOperation
{
    Runtime, PutRuntime,
    TestProvider,
    TestModel,
    Providers,
    PutProvider,
    Models,
    PutModel,
    TenantUsage,
    TenantsUsage,
    DeleteProvider,
    DeleteModel,
    AvailableModels,
    EngagementModels,
    TrainEngagementModel,
    ActivateEngagementModel,
    SetEngagementModelThreshold,
    DeleteEngagementModel
}

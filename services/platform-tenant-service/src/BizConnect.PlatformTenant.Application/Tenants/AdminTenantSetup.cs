using MediatR;
using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
namespace BizConnect.PlatformTenant.Application.Tenants;

public sealed class CreateManagedTenantRequest
{
    public Guid ClientRequestId { get; init; }
    public string LegalName { get; init; } = "";
    public string? ShortName { get; init; }
    public string ContactEmail { get; init; } = "";
    public string? ContactPhone { get; init; }
    public string? AddressText { get; init; }
    public string AdministratorEmail { get; init; } = "";
    public string AdministratorName { get; init; } = "";
}
public sealed record ManagedTenantCreated(Guid TenantId, Guid RegistrationId, Guid AdministratorAccountId, bool EmailAccepted);
public sealed record SelectInitialPlanRequest(Guid PlanVersionId);
public interface IAdminTenantSetup
{
    Task<ManagedTenantCreated> CreateAsync(CreateManagedTenantRequest request, CancellationToken ct);
    Task<Guid> SelectPlanAsync(Guid registrationId, Guid planVersionId, CancellationToken ct);
}
public sealed record CreateManagedTenantCommand(CreateManagedTenantRequest Request) : ICommand<ManagedTenantCreated>;
public sealed class CreateManagedTenantHandler(IAdminTenantSetup setup) : IRequestHandler<CreateManagedTenantCommand, ManagedTenantCreated>
{
    public Task<ManagedTenantCreated> Handle(CreateManagedTenantCommand request, CancellationToken ct) => setup.CreateAsync(request.Request, ct);
}
public sealed record SelectInitialPlanCommand(Guid RegistrationId, Guid PlanVersionId) : ICommand<Guid>;
public sealed class SelectInitialPlanHandler(IAdminTenantSetup setup) : IRequestHandler<SelectInitialPlanCommand, Guid>
{
    public Task<Guid> Handle(SelectInitialPlanCommand request, CancellationToken ct) => setup.SelectPlanAsync(request.RegistrationId, request.PlanVersionId, ct);
}

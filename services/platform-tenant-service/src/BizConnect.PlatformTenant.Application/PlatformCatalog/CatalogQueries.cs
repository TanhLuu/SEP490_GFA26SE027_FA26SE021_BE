using MediatR;

namespace BizConnect.PlatformTenant.Application.PlatformCatalog;

public sealed record GetImplementedCatalogQuery : IRequest<ImplementedCatalogResponse>;
public sealed class GetImplementedCatalogHandler : IRequestHandler<GetImplementedCatalogQuery, ImplementedCatalogResponse>
{
    public Task<ImplementedCatalogResponse> Handle(GetImplementedCatalogQuery query, CancellationToken ct) => Task.FromResult(ImplementedCatalog.Definition);
}
public sealed record GetAdminPlanDetailQuery(Guid PlanId) : IRequest<PlatformPlanDetailResponse>;
public sealed class GetAdminPlanDetailHandler(IPlatformCatalogService service) : IRequestHandler<GetAdminPlanDetailQuery, PlatformPlanDetailResponse>
{
    public Task<PlatformPlanDetailResponse> Handle(GetAdminPlanDetailQuery query, CancellationToken ct) => service.GetAdminPlanAsync(query.PlanId, ct);
}
public sealed record DeleteCatalogDefinitionCommand(Guid Id, bool Feature) : IRequest;
public sealed class DeleteCatalogDefinitionHandler(IPlatformCatalogService service) : IRequestHandler<DeleteCatalogDefinitionCommand>
{
    public Task Handle(DeleteCatalogDefinitionCommand command, CancellationToken ct) => service.DeleteDefinitionAsync(command.Id, command.Feature, ct);
}

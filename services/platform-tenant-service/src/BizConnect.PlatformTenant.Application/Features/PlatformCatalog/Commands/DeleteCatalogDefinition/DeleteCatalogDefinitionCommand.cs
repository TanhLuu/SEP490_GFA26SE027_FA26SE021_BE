using MediatR;


namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.DeleteCatalogDefinition;
public sealed record DeleteCatalogDefinitionCommand(Guid Id, bool Feature) : IRequest;

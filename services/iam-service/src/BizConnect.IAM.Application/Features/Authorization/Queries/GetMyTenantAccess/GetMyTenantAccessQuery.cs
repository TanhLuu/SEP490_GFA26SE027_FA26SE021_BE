using MediatR;
namespace BizConnect.IAM.Application.Features.Authorization.Queries.GetMyTenantAccess;
public sealed record GetMyTenantAccessQuery : IRequest<EffectivePermissions?>;

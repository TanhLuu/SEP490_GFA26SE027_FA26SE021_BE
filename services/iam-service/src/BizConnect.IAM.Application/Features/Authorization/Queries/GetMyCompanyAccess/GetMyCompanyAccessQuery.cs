using MediatR;

namespace BizConnect.IAM.Application.Features.Authorization.Queries.GetMyCompanyAccess;

// Self-only COMPANY discovery. No caller-supplied account, company, role or scope selectors.
public sealed record GetMyCompanyAccessQuery : IRequest<EffectivePermissions?>;

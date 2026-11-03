using BizConnect.B2BNetworking.Application.Features.Directory;
using MediatR;

using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Directory.Queries.GetCompanyDirectoryProfile;

public sealed record GetCompanyDirectoryProfileQuery(Guid TenantId, Guid CompanyId) : IQuery<CompanyView>;

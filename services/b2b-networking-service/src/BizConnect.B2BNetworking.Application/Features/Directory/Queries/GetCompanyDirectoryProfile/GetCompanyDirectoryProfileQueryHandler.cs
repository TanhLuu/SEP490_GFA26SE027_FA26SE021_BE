using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Directory.Queries.GetCompanyDirectoryProfile;

public sealed class GetCompanyDirectoryProfileQueryHandler(ICurrentActor actor, ICompanyDirectoryStore repository)
    : IRequestHandler<GetCompanyDirectoryProfileQuery, CompanyView>
{
    public async Task<CompanyView> Handle(GetCompanyDirectoryProfileQuery request, CancellationToken cancellationToken)
    {
        var access = await new DirectoryAuthorization(actor, repository).AuthorizeAsync(request.TenantId, cancellationToken);
        return await repository.GetAsync(request.CompanyId, access, cancellationToken)
            ?? throw new RequestFailure(404, "COMPANY_NOT_FOUND");
    }
}

using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Authorization;
using MediatR;

namespace BizConnect.IAM.Application.Features.Authentication.Queries.GetMyDevices;

public sealed class GetMyDevicesQueryHandler(IAuthenticationStore store) : IRequestHandler<GetMyDevicesQuery, IReadOnlyList<DeviceView>>
{
    public Task<IReadOnlyList<DeviceView>> Handle(GetMyDevicesQuery request, CancellationToken cancellationToken)
    {
        ScopeRules.Pagination(request.PageNumber, request.PageSize);
        return store.DevicesAsync(request.AccountId, cancellationToken, request.PageNumber, request.PageSize);
    }
}

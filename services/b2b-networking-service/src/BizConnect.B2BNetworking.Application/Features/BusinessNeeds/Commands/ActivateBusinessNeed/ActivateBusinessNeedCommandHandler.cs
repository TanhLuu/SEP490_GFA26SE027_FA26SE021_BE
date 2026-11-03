using System.Text.Json;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.ActivateBusinessNeed;

public sealed class ActivateBusinessNeedCommandHandler(BusinessNeedActions mutations) : IRequestHandler<ActivateBusinessNeedCommand, BusinessNeedView>
{
    public Task<BusinessNeedView> Handle(ActivateBusinessNeedCommand request, CancellationToken ct) =>
        mutations.ChangeAsync(request.CompanyId, request.BusinessNeedId, request.ExpectedVersion, "Activated", null, null, ct);
}

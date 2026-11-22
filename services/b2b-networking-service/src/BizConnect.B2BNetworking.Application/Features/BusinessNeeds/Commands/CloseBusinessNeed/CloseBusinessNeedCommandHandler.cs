using System.Text.Json;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.CloseBusinessNeed;

public sealed class CloseBusinessNeedCommandHandler(BusinessNeedActions mutations) : IRequestHandler<CloseBusinessNeedCommand, BusinessNeedView>
{
    public Task<BusinessNeedView> Handle(CloseBusinessNeedCommand request, CancellationToken ct) =>
        mutations.ChangeAsync(request.CompanyId, request.BusinessNeedId, request.ExpectedVersion, "Closed", null, null, ct);
}

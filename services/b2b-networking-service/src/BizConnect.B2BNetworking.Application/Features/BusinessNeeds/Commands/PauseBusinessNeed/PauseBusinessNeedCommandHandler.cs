using System.Text.Json;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.PauseBusinessNeed;

public sealed class PauseBusinessNeedCommandHandler(BusinessNeedActions mutations) : IRequestHandler<PauseBusinessNeedCommand, BusinessNeedView>
{
    public Task<BusinessNeedView> Handle(PauseBusinessNeedCommand request, CancellationToken ct) =>
        mutations.ChangeAsync(request.CompanyId, request.BusinessNeedId, request.ExpectedVersion, "Paused", null, null, ct);
}

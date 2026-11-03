using System.Text.Json;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.ChangeBusinessNeedExpiry;

public sealed class ChangeBusinessNeedExpiryCommandHandler(BusinessNeedActions mutations) : IRequestHandler<ChangeBusinessNeedExpiryCommand, BusinessNeedView>
{
    public Task<BusinessNeedView> Handle(ChangeBusinessNeedExpiryCommand request, CancellationToken ct) =>
        mutations.ChangeAsync(request.CompanyId, request.BusinessNeedId, request.ExpectedVersion, "DisplayExpiryChanged", null, null, ct, request.ExpiresAt, true);
}

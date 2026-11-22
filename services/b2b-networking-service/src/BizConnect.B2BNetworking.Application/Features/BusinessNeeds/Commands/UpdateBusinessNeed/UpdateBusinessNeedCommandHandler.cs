using System.Text.Json;
using BizConnect.B2BNetworking.Domain.Rules;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.UpdateBusinessNeed;

public sealed class UpdateBusinessNeedCommandHandler(BusinessNeedActions mutations) : IRequestHandler<UpdateBusinessNeedCommand, BusinessNeedView>
{
    public Task<BusinessNeedView> Handle(UpdateBusinessNeedCommand request, CancellationToken ct) =>
        mutations.ChangeAsync(request.CompanyId, request.BusinessNeedId, request.ExpectedVersion, "Updated", request.Details, request.AssociationScopeTenantIds, ct, request.ExpiresAt, request.ChangeExpiry);
}

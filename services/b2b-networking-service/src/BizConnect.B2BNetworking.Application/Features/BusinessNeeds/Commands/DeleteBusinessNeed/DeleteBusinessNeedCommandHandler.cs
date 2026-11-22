using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Domain.Rules;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.DeleteBusinessNeed;

public sealed class DeleteBusinessNeedCommandHandler(ICurrentActor actor, IBusinessNeedStore repository, IBusinessNeedUnitOfWork unitOfWork)
    : IRequestHandler<DeleteBusinessNeedCommand>
{
    public Task Handle(DeleteBusinessNeedCommand request, CancellationToken ct)
    {
        BusinessNeedAuthorization.RequireCompanyOwner(actor, request.CompanyId);
        return BusinessNeedExecution.RunAsync(() => unitOfWork.ExecuteAsync(async token =>
        {
            var need = await repository.GetForMutationAsync(request.CompanyId, request.BusinessNeedId, token)
                ?? throw new RequestFailure(404, "BUSINESS_NEED_NOT_FOUND");
            need.EnsureDeletable(request.ExpectedVersion);
            repository.Remove(need);
            return true;
        }, ct));
    }
}

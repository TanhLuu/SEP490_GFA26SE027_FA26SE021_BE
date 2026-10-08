using System.Text.Json;
using BizConnect.B2BNetworking.Domain;
using MediatR;

namespace BizConnect.B2BNetworking.Application.BusinessNeeds;

public sealed record CreateBusinessNeedCommand(Guid CompanyId, BusinessNeedDetails Details,
    IReadOnlyCollection<Guid> AssociationScopeTenantIds) : IRequest<BusinessNeedView>;
public sealed record UpdateBusinessNeedCommand(Guid CompanyId, Guid BusinessNeedId, BusinessNeedDetails Details,
    IReadOnlyCollection<Guid> AssociationScopeTenantIds, long ExpectedVersion) : IRequest<BusinessNeedView>;
public sealed record ActivateBusinessNeedCommand(Guid CompanyId, Guid BusinessNeedId, long ExpectedVersion) : IRequest<BusinessNeedView>;
public sealed record PauseBusinessNeedCommand(Guid CompanyId, Guid BusinessNeedId, long ExpectedVersion) : IRequest<BusinessNeedView>;
public sealed record CloseBusinessNeedCommand(Guid CompanyId, Guid BusinessNeedId, long ExpectedVersion) : IRequest<BusinessNeedView>;

public sealed class BusinessNeedMutations(ICurrentActor actor, IBusinessNeedRepository repository,
    IBusinessNeedUnitOfWork unitOfWork, IOutboxRepository outbox, IClock clock)
{
    public Task<BusinessNeedView> CreateAsync(CreateBusinessNeedCommand request, CancellationToken ct)
    {
        var account = BusinessNeedAuthorization.RequireCompanyOwner(actor, request.CompanyId);
        return BusinessNeedExecution.RunAsync(() => unitOfWork.ExecuteAsync(async token =>
        {
            await BusinessNeedAuthorization.RequireActiveCompanyAsync(repository, request.CompanyId, token);
            var scopes = BusinessNeedPolicy.Validate(request.Details, request.AssociationScopeTenantIds);
            await BusinessNeedAuthorization.RequireScopesAsync(repository, request.CompanyId, scopes, token);
            var need = BusinessNeed.Create(request.CompanyId, account, request.Details, scopes, clock.UtcNow);
            repository.Add(need);
            await AppendEventAsync(need, "Created", token);
            return BusinessNeedView.From(need);
        }, ct));
    }

    public Task<BusinessNeedView> ChangeAsync(Guid companyId, Guid needId, long expectedVersion,
        string action, BusinessNeedDetails? details, IReadOnlyCollection<Guid>? scopes, CancellationToken ct)
    {
        BusinessNeedAuthorization.RequireCompanyOwner(actor, companyId);
        return BusinessNeedExecution.RunAsync(() => unitOfWork.ExecuteAsync(async token =>
        {
            await BusinessNeedAuthorization.RequireActiveCompanyAsync(repository, companyId, token);
            var need = await repository.GetForMutationAsync(companyId, needId, token)
                ?? throw new RequestFailure(404, "BUSINESS_NEED_NOT_FOUND");
            need.CheckVersion(expectedVersion);
            if (action == "Updated")
            {
                var normalized = BusinessNeedPolicy.Validate(details!, scopes!);
                await BusinessNeedAuthorization.RequireScopesAsync(repository, companyId, normalized, token);
                need.Update(details!, normalized, expectedVersion, clock.UtcNow);
            }
            else if (action == "Activated")
            {
                var normalized = BusinessNeedPolicy.Validate(need.Details, need.Scopes.Select(x => x.TenantId).ToArray());
                await BusinessNeedAuthorization.RequireScopesAsync(repository, companyId, normalized, token);
                need.Activate(expectedVersion, clock.UtcNow);
            }
            else if (action == "Paused") need.Pause(expectedVersion, clock.UtcNow);
            else if (action == "Closed") need.Close(expectedVersion, clock.UtcNow);
            else throw new RequestFailure(400, "INVALID_NEED_ACTION");
            await AppendEventAsync(need, action, token);
            return BusinessNeedView.From(need);
        }, ct));
    }

    private Task AppendEventAsync(BusinessNeed need, string action, CancellationToken ct) =>
        outbox.AddAsync(new OutboxMessage
        {
            EventId = Guid.NewGuid(),
            EventType = "BizConnect.B2BNetworking.BusinessNeed" + action + ".v1",
            AggregateType = "BusinessNeed",
            AggregateId = need.BusinessNeedId,
            PayloadVersion = 1,
            Payload = JsonSerializer.Serialize(new BusinessNeedChangedV1(need.BusinessNeedId, need.CompanyId,
                need.Version, need.Status, need.Visibility, need.UpdatedAt)),
            OccurredAt = need.UpdatedAt
        }, ct);
}

public sealed class CreateBusinessNeedHandler(BusinessNeedMutations mutations) : IRequestHandler<CreateBusinessNeedCommand, BusinessNeedView>
{
    public Task<BusinessNeedView> Handle(CreateBusinessNeedCommand request, CancellationToken ct) => mutations.CreateAsync(request, ct);
}
public sealed class UpdateBusinessNeedHandler(BusinessNeedMutations mutations) : IRequestHandler<UpdateBusinessNeedCommand, BusinessNeedView>
{
    public Task<BusinessNeedView> Handle(UpdateBusinessNeedCommand request, CancellationToken ct) =>
        mutations.ChangeAsync(request.CompanyId, request.BusinessNeedId, request.ExpectedVersion, "Updated", request.Details, request.AssociationScopeTenantIds, ct);
}
public sealed class ActivateBusinessNeedHandler(BusinessNeedMutations mutations) : IRequestHandler<ActivateBusinessNeedCommand, BusinessNeedView>
{
    public Task<BusinessNeedView> Handle(ActivateBusinessNeedCommand request, CancellationToken ct) =>
        mutations.ChangeAsync(request.CompanyId, request.BusinessNeedId, request.ExpectedVersion, "Activated", null, null, ct);
}
public sealed class PauseBusinessNeedHandler(BusinessNeedMutations mutations) : IRequestHandler<PauseBusinessNeedCommand, BusinessNeedView>
{
    public Task<BusinessNeedView> Handle(PauseBusinessNeedCommand request, CancellationToken ct) =>
        mutations.ChangeAsync(request.CompanyId, request.BusinessNeedId, request.ExpectedVersion, "Paused", null, null, ct);
}
public sealed class CloseBusinessNeedHandler(BusinessNeedMutations mutations) : IRequestHandler<CloseBusinessNeedCommand, BusinessNeedView>
{
    public Task<BusinessNeedView> Handle(CloseBusinessNeedCommand request, CancellationToken ct) =>
        mutations.ChangeAsync(request.CompanyId, request.BusinessNeedId, request.ExpectedVersion, "Closed", null, null, ct);
}


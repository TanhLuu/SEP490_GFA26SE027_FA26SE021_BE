using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Domain.Rules;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.CreateBusinessNeed;

/// <summary>A company owner creates a draft post shared with the chosen associations.</summary>
public sealed class CreateBusinessNeedCommandHandler(ICurrentActor actor, IBusinessNeedStore repository,
    IBusinessNeedUnitOfWork unitOfWork, IClock clock, BusinessNeedActions needs) : IRequestHandler<CreateBusinessNeedCommand, BusinessNeedView>
{
    public Task<BusinessNeedView> Handle(CreateBusinessNeedCommand request, CancellationToken ct)
    {
        var account = BusinessNeedAuthorization.RequireCompanyOwner(actor, request.CompanyId);
        return BusinessNeedExecution.RunAsync(async () =>
        {
            var resolved = request.Details;
            var created = await unitOfWork.ExecuteAsync(async token =>
            {
                await BusinessNeedAuthorization.RequireActiveCompanyAsync(repository, request.CompanyId, token);
                var category = await repository.SelectableCategoryAsync(resolved.ProductCategoryId, token);
                await repository.ValidateTradeReferencesAsync(resolved.Trade, null, token);
                var scopes = BusinessNeedPolicy.Validate(resolved, request.AssociationScopeTenantIds);
                await BusinessNeedAuthorization.RequireScopesAsync(repository, request.CompanyId, scopes, token);
                var need = BusinessNeedRules.Create(request.CompanyId, account, resolved, scopes, clock.UtcNow, request.ExpiresAt);
                need.ProductCategory = category;
                repository.Add(need);
                await needs.AppendEventAsync(need, "Created", token);
                return need;
            }, ct);
            return BusinessNeedView.From(created, clock.UtcNow);
        });
    }
}

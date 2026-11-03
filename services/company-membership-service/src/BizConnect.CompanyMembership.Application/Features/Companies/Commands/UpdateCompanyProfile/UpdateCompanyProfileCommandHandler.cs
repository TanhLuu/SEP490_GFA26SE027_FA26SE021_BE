using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.UpdateCompanyProfile;
public sealed class UpdateCompanyProfileCommandHandler(CompanyProfileActions actions, ICompanyDataStore store, IBusinessActor actor, TimeProvider clock) : IRequestHandler<UpdateCompanyProfileCommand, CompanyView>
{
    public async Task<CompanyView> Handle(UpdateCompanyProfileCommand request, CancellationToken cancellationToken)
    {
        var r = await HandleCoreAsync(request, cancellationToken);
        return CompanyView.From(r);
    }

    private Task<Company> HandleCoreAsync(UpdateCompanyProfileCommand request, CancellationToken cancellationToken)
    {
        var id = request.CompanyId;
        var input = request.Input;
        var ct = cancellationToken;
        return actions.WriteAsync(id, input.Version, async () =>
        {
            var company = CompanyProfileActions.Found(await store.FindAsync<Company>(x => x.CompanyId == id, ct));
            // Identity and contact values change only through a verification case the platform approves.
            CompanyProfileRules.ValidateFree(input.Description, input.LogoObjectKey);
            var description = input.Description!.Trim();
            var logo = string.IsNullOrWhiteSpace(input.LogoObjectKey) ? null : input.LogoObjectKey.Trim();
            var now = clock.GetUtcNow();
            ProfileHistory.Record(store, id, "DESCRIPTION", company.Description, description, ProfileChangeSource.OWNER_EDIT, null, actor.AccountId, now);
            ProfileHistory.Record(store, id, "LOGO", company.LogoObjectKey, logo, ProfileChangeSource.OWNER_EDIT, null, actor.AccountId, now);
            company.Description = description;
            company.LogoObjectKey = logo;
            return company;
        }, ct);
    }
}

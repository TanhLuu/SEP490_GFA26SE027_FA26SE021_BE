using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.UpdatePublicProfileSettings;
public sealed class UpdatePublicProfileSettingsCommandHandler(CompanyProfileActions actions, ICompanyDataStore store, IBusinessActor actor, TimeProvider clock) : IRequestHandler<UpdatePublicProfileSettingsCommand, CompanyView>
{
    public async Task<CompanyView> Handle(UpdatePublicProfileSettingsCommand request, CancellationToken cancellationToken)
    {
        var r = await HandleCoreAsync(request, cancellationToken);
        return CompanyView.From(r);
    }

    private Task<Company> HandleCoreAsync(UpdatePublicProfileSettingsCommand request, CancellationToken cancellationToken)
    {
        var id = request.CompanyId;
        var input = request.Input;
        var ct = cancellationToken;
        return actions.WriteAsync(id, input.Version, async () =>
        {
            Rules.Require(input.ShowDescription.HasValue && input.ShowFoundedDate.HasValue && input.ShowEmail.HasValue && input.ShowPhone.HasValue && input.ShowAddress.HasValue, 400, "PUBLIC_PROFILE_SETTINGS_REQUIRED");
            var company = CompanyProfileActions.Found(await store.FindAsync<Company>(x => x.CompanyId == id, ct));
            Rules.Require(!(input.ShowDescription == true && string.IsNullOrWhiteSpace(company.Description)) && !(input.ShowFoundedDate == true && company.FoundedDate is null) && !(input.ShowEmail == true && string.IsNullOrWhiteSpace(company.Email)) && !(input.ShowPhone == true && string.IsNullOrWhiteSpace(company.Phone)) && !(input.ShowAddress == true && string.IsNullOrWhiteSpace(company.Address)), 400, "PUBLIC_PROFILE_FIELD_EMPTY");
            var before = CompanyProfileActions.PublicSettings(company);
            company.PublicShowDescription = input.ShowDescription!.Value;
            company.PublicShowFoundedDate = input.ShowFoundedDate!.Value;
            company.PublicShowEmail = input.ShowEmail!.Value;
            company.PublicShowPhone = input.ShowPhone!.Value;
            company.PublicShowAddress = input.ShowAddress!.Value;
            company.PublicShowRepresentative = input.ShowRepresentative;
            ProfileHistory.Record(store, id, "PUBLIC_SETTINGS", before, CompanyProfileActions.PublicSettings(company), ProfileChangeSource.OWNER_EDIT, null, actor.AccountId, clock.GetUtcNow());
            return company;
        }, ct);
    }
}

using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.UpdatePublicProfileSettings;
public sealed class UpdatePublicProfileSettingsCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ICompanyDirectoryStore directoryStore, MediatR.ISender mediator, ICompanyRepresentativeLookup? representatives = null) : CompanyProfileContext(store, actor, clock, directoryStore, mediator, representatives), IRequestHandler<UpdatePublicProfileSettingsCommand, Company>
{
    public Task<Company> Handle(UpdatePublicProfileSettingsCommand request, CancellationToken cancellationToken)
    {
        var id = request.CompanyId;
        var input = request.Input;
        var ct = cancellationToken;
        return WriteAsync(id, input.Version, async () =>
        {
            Rules.Require(input.ShowDescription.HasValue && input.ShowFoundedDate.HasValue && input.ShowEmail.HasValue && input.ShowPhone.HasValue && input.ShowAddress.HasValue, 400, "PUBLIC_PROFILE_SETTINGS_REQUIRED");
            var company = Found(await store.FindAsync<Company>(x => x.CompanyId == id, ct));
            Rules.Require(!(input.ShowDescription == true && string.IsNullOrWhiteSpace(company.Description)) && !(input.ShowFoundedDate == true && company.FoundedDate is null) && !(input.ShowEmail == true && string.IsNullOrWhiteSpace(company.Email)) && !(input.ShowPhone == true && string.IsNullOrWhiteSpace(company.Phone)) && !(input.ShowAddress == true && string.IsNullOrWhiteSpace(company.Address)), 400, "PUBLIC_PROFILE_FIELD_EMPTY");
            var before = PublicSettings(company);
            company.PublicShowDescription = input.ShowDescription!.Value;
            company.PublicShowFoundedDate = input.ShowFoundedDate!.Value;
            company.PublicShowEmail = input.ShowEmail!.Value;
            company.PublicShowPhone = input.ShowPhone!.Value;
            company.PublicShowAddress = input.ShowAddress!.Value;
            company.PublicShowRepresentative = input.ShowRepresentative;
            ProfileHistory.Record(store, id, "PUBLIC_SETTINGS", before, PublicSettings(company), ProfileChangeSource.OWNER_EDIT, null, actor.AccountId, clock.GetUtcNow());
            return company;
        }, ct);
    }
}

using BizConnect.B2BNetworking.Application.Common;
using MediatR;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Application.Features.Meetings;

namespace BizConnect.B2BNetworking.Application.Features.BusinessCards.Queries.GetPersonalBusinessCard;

public sealed class GetPersonalBusinessCardQueryHandler(IBusinessCardProfiles profiles, IBusinessCardOwnerProfile profile,
    IMeetingParticipantVerifier verifier, ICurrentActor actor, ICompanyAuthority authority)
    : IRequestHandler<GetPersonalBusinessCardQuery, PersonalBusinessCardView>
{
    public async Task<PersonalBusinessCardView> Handle(GetPersonalBusinessCardQuery r, CancellationToken ct)
    {
        var account = NetworkingExecution.Owner(actor, r.CompanyId);
        if (!await verifier.RepresentsAsync(account, r.CompanyId, ct)) throw new RequestFailure(403, "BUSINESS_CARD_OWNERSHIP_NOT_VERIFIED");
        if (!await authority.RefreshAsync(r.CompanyId, ct)) throw new RequestFailure(403, "ACTIVE_COMPANY_REQUIRED");
        var details = await profiles.ReadAsync(r.CompanyId, true, ct);
        var name = await profile.NameAsync(account, ct);
        return new(details with { RepresentativeName = name }, CompanyCardQr.For(r.CompanyId));
    }
}

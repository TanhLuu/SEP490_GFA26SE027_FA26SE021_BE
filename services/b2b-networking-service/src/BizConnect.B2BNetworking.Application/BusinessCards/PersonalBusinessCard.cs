using System.Security.Cryptography;
using System.Text;
using MediatR;
using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Application.Networking;
using BizConnect.B2BNetworking.Application.Meetings;
namespace BizConnect.B2BNetworking.Application.BusinessCards;

public interface IBusinessCardOwnerProfile { Task<string> NameAsync(Guid accountId, CancellationToken ct); }
public sealed record BusinessCardShare(Guid CardId, byte[] Fingerprint);
public interface IBusinessCardShareTokens
{
    string Protect(BusinessCard card);
    BusinessCardShare? Read(string token);
}
public sealed record PersonalBusinessCardView(BusinessCardView Card, string CompanyDisplayName, string? QrToken);
public sealed record EnsurePersonalBusinessCardCommand(Guid CompanyId, bool Rotate = false) : IRequest<PersonalBusinessCardView>;

public sealed class EnsurePersonalBusinessCardHandler(IBusinessCardRepository repository, IBusinessCardUnitOfWork uow,
    IBusinessCardOwnerProfile profile, IBusinessCardShareTokens tokens, IMeetingParticipantVerifier verifier,
    ICurrentActor actor, IClock clock, IOutboxRepository outbox) : IRequestHandler<EnsurePersonalBusinessCardCommand, PersonalBusinessCardView>
{
    public static Guid CardId(Guid company, Guid account) => new(SHA256.HashData(Encoding.UTF8.GetBytes($"personal-card:v1:{company:D}:{account:D}")).AsSpan(0, 16));
    public async Task<PersonalBusinessCardView> Handle(EnsurePersonalBusinessCardCommand r, CancellationToken ct)
    {
        var account = NetworkingExecution.Owner(actor, r.CompanyId);
        if (!await verifier.RepresentsAsync(account, r.CompanyId, ct)) throw new RequestFailure(403, "BUSINESS_CARD_OWNERSHIP_NOT_VERIFIED");
        var name = await profile.NameAsync(account, ct);
        // A deterministic primary key prevents duplicate default cards across hosts. Retry a losing
        // serializable transaction with a clean tracker; never retry a user-requested rotation.
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return await BusinessCardExecution.RunAsync(() => uow.ExecuteAsync(async token =>
                {
                    var company = await repository.CompanyAsync(r.CompanyId, token);
                    if (company?.Status != "ACTIVE") throw new RequestFailure(403, "ACTIVE_COMPANY_REQUIRED");
                    var id = CardId(r.CompanyId, account);
                    var card = await repository.OwnAsync(r.CompanyId, account, id, token);
                    if (card is null)
                    {
                        card = BusinessCard.Issue(r.CompanyId, account, name, null, RandomNumberGenerator.GetBytes(32), clock.UtcNow, null, id);
                        repository.Add(card);
                        await CardEvents.RecordAsync(outbox, card, "Issued", clock.UtcNow, token);
                    }
                    else
                    {
                        card.UpdatePersonalProfile(name);
                        if (r.Rotate)
                        {
                            card.RenewPersonalCode(RandomNumberGenerator.GetBytes(32));
                            await CardEvents.RecordAsync(outbox, card, "CodeChanged", clock.UtcNow, token);
                        }
                    }
                    return new PersonalBusinessCardView(BusinessCardView.From(card), company.DisplayName,
                        card.IsUsable(clock.UtcNow) ? tokens.Protect(card) : null);
                }, ct));
            }
            catch (RequestFailure e) when (!r.Rotate && attempt < 2 && e.Status == 409 &&
                e.Code is "BUSINESS_CARD_STATE_CONFLICT" or "BUSINESS_CARD_ISSUANCE_CONFLICT") { }
        }
    }
}

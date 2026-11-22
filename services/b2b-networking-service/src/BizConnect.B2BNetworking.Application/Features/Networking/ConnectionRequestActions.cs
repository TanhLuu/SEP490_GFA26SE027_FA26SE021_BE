using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.MembershipBenefits;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.RequestConnection;

namespace BizConnect.B2BNetworking.Application.Features.Networking;

/// <summary>Requests a connection, or asks again after a decline/close, with the context (event, post, introduction, scanned card) it came from.</summary>
public sealed class ConnectionRequestActions(ICurrentActor actor, IEventConnectionVerifier events, INetworkingStore repository,
    ConnectionContextValidator contexts, INetworkingUnitOfWork unitOfWork, IClock clock, MemberBenefitGate benefits,
    NetworkingActions networking, NetworkingOptions? options = null)
{
    public Task<ConnectionView> RequestAsync(RequestConnectionCommand r, CancellationToken ct) =>
        NetworkingExecution.RunAsync(async () =>
        {
            var account = NetworkingExecution.Owner(actor, r.CompanyId);
            var pair = CompanyPairRules.Create(r.CompanyId, r.TargetCompanyId);
            NetworkingPolicy.Context(r.TenantId, r.SourceType, r.SourceRefId);
            var reason = NetworkingPolicy.OptionalText(r.Reason);
            EventContextProof? proof = null;
            if (r.SourceType == "EVENT")
                proof = await events.VerifyAsync(r.SourceRefId!.Value, r.TenantId, r.CompanyId, r.TargetCompanyId, ct);
            var candidate = ConnectionRules.Request(r.CompanyId, r.TargetCompanyId, clock.UtcNow);
            var existing = await repository.FindPairAsync(pair, ct);
            var previousVersion = existing?.Version;
            var retry = existing?.Status is ConnectionStatus.DECLINED or ConnectionStatus.CLOSED or ConnectionStatus.CANCELLED;
            var reservations = existing is null || retry
                ? new[] { MemberBenefitGate.Reservation(r.TenantId, r.CompanyId, "B2B_CONNECTION_REQUEST",
                    "connection:" + candidate.ConnectionId.ToString("N"), candidate.ConnectionId.ToString("N")) } : [];
            return await benefits.ExecuteAsync(reservations, () => unitOfWork.ExecuteAsync(async token =>
            {
                await contexts.ValidateAsync(r.TenantId, r.CompanyId, r.TargetCompanyId, r.SourceType, r.SourceRefId, proof, token);
                var connection = await repository.FindPairAsync(pair, token);
                if (connection is not null)
                {
                    ConnectionPrivacy.RequireAvailableTo(connection, r.CompanyId);
                    if (retry)
                    {
                        if (connection.Version != previousVersion) throw new RequestFailure(409, "CONNECTION_VERSION_CONFLICT");
                        var before = connection.Status;
                        var cooldown = await repository.IsCurrentUnblockByAsync(connection, account, token)
                            ? TimeSpan.Zero : TimeSpan.FromSeconds((options ?? new()).RetryCooldownSeconds);
                        var requestedAt = clock.UtcNow;
                        connection.RequestAgain(r.CompanyId, requestedAt, cooldown);
                        repository.Add(ConnectionHistoryRules.Create(connection.ConnectionId, before, ConnectionStatus.PENDING, account, reason, requestedAt));
                        await networking.ConnectionEventAsync(connection, "Requested", token);
                    }
                    else connection.RequireReusable();
                    if (!retry && connection.Status == ConnectionStatus.PENDING) throw new RequestFailure(409, "CONNECTION_PAIR_ALREADY_PENDING");
                    if (!await repository.HasContextAsync(connection.ConnectionId, r.TenantId, r.SourceType, r.SourceRefId, token))
                        repository.Add(ConnectionContextRules.Create(connection.ConnectionId, r.TenantId, r.SourceType, r.SourceRefId, clock.UtcNow));
                    return ConnectionView.From(connection, r.CompanyId); // No lifecycle/version/history reset for provenance.
                }
                connection = candidate;
                repository.Add(connection);
                repository.Add(ConnectionContextRules.Create(connection.ConnectionId, r.TenantId, r.SourceType, r.SourceRefId, clock.UtcNow));
                repository.Add(ConnectionHistoryRules.Create(connection.ConnectionId, null, ConnectionStatus.PENDING, account, reason, clock.UtcNow));
                await networking.ConnectionEventAsync(connection, "Requested", token);
                return ConnectionView.From(connection, r.CompanyId);
            }, ct), ct, result => result.ConnectionId == candidate.ConnectionId || retry && result.Status == "PENDING" && result.Version == previousVersion + 1);
        });
}

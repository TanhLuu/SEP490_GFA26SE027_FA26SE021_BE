using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Application.Features.CheckIn.Commands.RecordAttendance;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.PromoteEventWaitlist;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.CheckIn;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.CheckIn.Commands.SyncOfflineCheckIn;
public sealed class SyncOfflineCheckInCommandHandler(IEventRegistrationStore registrationStore, ISender sender, ICheckInStore repository, TimeProvider clock, ICommunityAccessAuthorizer authorizer, IEventMutationStore mutations, IOutboxStore outbox) : IRequestHandler<SyncOfflineCheckInCommand, OfflineReceipt>
{
    public Task<OfflineReceipt> Handle(SyncOfflineCheckInCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var eventId = message.EventId;
        var request = message.Request;
        CheckInRules.Staff(authorizer, tenant);
        request = request with
        {
            ClientCheckedInAt = OfflineCheckInOperationRules.NormalizeTime(request.ClientCheckedInAt)
        };
        if (request.ClientOperationId == Guid.Empty || request.RegistrationId == Guid.Empty || request.DeviceId is null || request.DeviceId.Length > 150)
            throw new ArgumentException("Invalid offline request.");
        return WithEventLockAsync(tenant, eventId, async e =>
        {
            var prior = await repository.OperationAsync(request.ClientOperationId, ct);
            if (prior is not null)
            {
                if (!OfflineCheckInOperationRules.Matches(prior, eventId, request.RegistrationId, request.DeviceId, request.ClientCheckedInAt))
                    throw new ConflictException();
                return new OfflineReceipt(prior.ClientOperationId, prior.Result, prior.ReceivedAt);
            }

            // Canonical FKs cannot store missing registrations; never link rejected operations to another tenant.
            if (!await repository.RegistrationInTenantAsync(tenant, request.RegistrationId, ct))
                throw new NotFoundException();
            var r = await registrationStore.RegistrationByIdAsync(eventId, request.RegistrationId, ct);
            var received = clock.GetUtcNow();
            var result = "REJECTED";
            if (r is not null && !string.IsNullOrWhiteSpace(request.DeviceId) && CheckInPolicy.Accepts(e, r, received) && CheckInPolicy.InWindow(e, request.ClientCheckedInAt))
            {
                var receipt = await sender.Send(new RecordAttendanceCommand(e, r, AttendanceMethod.OFFLINE_SYNC, null, request.ClientCheckedInAt), ct);
                result = receipt.Duplicate ? "DUPLICATE" : "ACCEPTED";
            }

            var operation = OfflineCheckInOperationRules.Create(request.ClientOperationId, eventId, request.RegistrationId, request.DeviceId, request.ClientCheckedInAt, received, result);
            repository.AddOperation(operation);
            return new OfflineReceipt(operation.ClientOperationId, operation.Result, operation.ReceivedAt);
        }, ct);
    }

    private Task<T> WithEventLockAsync<T>(Guid tenant, Guid id, Func<Event, Task<T>> action, CancellationToken ct) => mutations.InEventLockAsync(tenant, id, async entity =>
    {
        var e = entity ?? throw new BizConnect.CommunityEvent.Application.Common.NotFoundException();
        await sender.Send(new PromoteEventWaitlistCommand(e), ct);
        var result = await action(e);
        foreach (var r in mutations.ChangedRegistrations(e.EventId))
            outbox.Append(CommunityLifecycleMessages.Registration(e, r, clock.GetUtcNow()));
        await mutations.FlushAsync(ct);
        await sender.Send(new PromoteEventWaitlistCommand(e), ct);
        return result;
    }, ct);
}

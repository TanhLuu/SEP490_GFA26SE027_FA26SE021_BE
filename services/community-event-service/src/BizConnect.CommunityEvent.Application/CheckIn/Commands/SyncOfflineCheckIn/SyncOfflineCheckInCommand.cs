using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Domain.CheckIn;
using MediatR;

namespace BizConnect.CommunityEvent.Application.CheckIn.Commands.SyncOfflineCheckIn;

public sealed record SyncOfflineCheckInCommand(Guid Tenant, Guid EventId, OfflineRequest Request) : IRequest<OfflineReceipt>;

public sealed class SyncOfflineCheckInCommandHandler(
    IEventRepository events,
    ICheckInRepository repository,
    CheckInAccess access,
    TimeProvider clock,
    AttendanceRecorder recorder) : IRequestHandler<SyncOfflineCheckInCommand, OfflineReceipt>
{
    public Task<OfflineReceipt> Handle(SyncOfflineCheckInCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var eventId = message.EventId;
        var request = message.Request;
        access.Staff(tenant);
        request = request with { ClientCheckedInAt = OfflineCheckInOperation.NormalizeTime(request.ClientCheckedInAt) };
        if (request.ClientOperationId == Guid.Empty || request.RegistrationId == Guid.Empty || request.DeviceId is null || request.DeviceId.Length > 150)
            throw new ArgumentException("Invalid offline request.");
        return events.WithLockedAsync(tenant, eventId, async e =>
        {
            var prior = await repository.OperationAsync(request.ClientOperationId, ct);
            if (prior is not null)
            {
                if (!prior.Matches(eventId, request.RegistrationId, request.DeviceId, request.ClientCheckedInAt)) throw new ConflictException();
                return new OfflineReceipt(prior.ClientOperationId, prior.Result, prior.ReceivedAt);
            }
            // Canonical FKs cannot store missing registrations; never link rejected operations to another tenant.
            if (!await repository.RegistrationInTenantAsync(tenant, request.RegistrationId, ct)) throw new NotFoundException();
            var r = await events.RegistrationByIdAsync(eventId, request.RegistrationId, ct);
            var received = clock.GetUtcNow(); var result = "REJECTED";
            if (r is not null && !string.IsNullOrWhiteSpace(request.DeviceId) && CheckInPolicy.Accepts(e, r, received) && CheckInPolicy.InWindow(e, request.ClientCheckedInAt))
            {
                var receipt = await recorder.RecordAsync(e, r, AttendanceMethod.OFFLINE_SYNC, null, request.ClientCheckedInAt, ct);
                result = receipt.Duplicate ? "DUPLICATE" : "ACCEPTED";
            }
            var operation = OfflineCheckInOperation.Create(request.ClientOperationId, eventId, request.RegistrationId,
                request.DeviceId, request.ClientCheckedInAt, received, result);
            repository.AddOperation(operation);
            return new OfflineReceipt(operation.ClientOperationId, operation.Result, operation.ReceivedAt);
        }, ct);
    }
}

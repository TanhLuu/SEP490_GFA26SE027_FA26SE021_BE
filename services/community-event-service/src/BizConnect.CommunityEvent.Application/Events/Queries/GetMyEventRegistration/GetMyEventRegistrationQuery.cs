using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Events.Queries.GetMyEventRegistration;

public sealed record GetMyEventRegistrationQuery(Guid Tenant, Guid Id) : IRequest<EventRegistrationDto>;

public sealed class GetMyEventRegistrationQueryHandler(
    IEventRepository repository,
    EventAccess access) : IRequestHandler<GetMyEventRegistrationQuery, EventRegistrationDto>
{
    public async Task<EventRegistrationDto> Handle(GetMyEventRegistrationQuery message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        var context = await access.ResolveAsync(tenant, ct);
        if (await repository.FindAsync(tenant, id, ct) is null) throw new NotFoundException();
        var r = await repository.RegistrationAsync(id, context.AccountId, ct) ?? throw new NotFoundException();
        if (r.CompanyId != context.CompanyId) throw new NotFoundException();
        return EventRegistrationDto.From(r);
    }
}

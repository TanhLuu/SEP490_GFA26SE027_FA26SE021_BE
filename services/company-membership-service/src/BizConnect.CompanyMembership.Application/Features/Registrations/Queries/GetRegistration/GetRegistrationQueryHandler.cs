using MediatR;

using BizConnect.CompanyMembership.Application.Features.Registrations;
namespace BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistration;
public sealed class GetRegistrationQueryHandler(RegistrationActions actions) : IRequestHandler<GetRegistrationQuery, RegistrationView>
{
    public async Task<RegistrationView> Handle(GetRegistrationQuery request, CancellationToken cancellationToken)
    {
        var id = request.RegistrationId;
        var admin = request.Admin;
        var ct = cancellationToken;
        var registration = await actions.LoadAsync(id, admin, ct);
        return await actions.ViewAsync(registration, await actions.CompanyAsync(registration, ct), ct);
    }
}

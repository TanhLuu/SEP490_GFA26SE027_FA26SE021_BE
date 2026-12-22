using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Common;

namespace BizConnect.CompanyMembership.Application.Features.Registrations.Commands.CancelRegistration;
public sealed record CancelRegistrationCommand(Guid RegistrationId, ReviewCommand Input, bool Admin) : ICommand<RegistrationView>;

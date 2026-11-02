using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistration;
public sealed record GetRegistrationQuery(Guid RegistrationId, bool Admin) : IQuery<RegistrationView>;

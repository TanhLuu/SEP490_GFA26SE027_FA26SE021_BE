using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Registrations;
namespace BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistration;
public sealed record GetRegistrationQuery(Guid RegistrationId, bool Admin) : IQuery<RegistrationView>;

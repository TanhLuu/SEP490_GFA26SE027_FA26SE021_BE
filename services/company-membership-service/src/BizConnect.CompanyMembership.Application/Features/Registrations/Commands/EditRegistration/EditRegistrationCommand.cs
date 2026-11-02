using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Registrations.Commands.EditRegistration;
public sealed record EditRegistrationCommand(Guid RegistrationId, RegistrationInput Input) : ICommand<RegistrationView>;

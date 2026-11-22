using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Registrations;
namespace BizConnect.CompanyMembership.Application.Features.Registrations.Commands.EditRegistration;
public sealed record EditRegistrationCommand(Guid RegistrationId, RegistrationInput Input) : ICommand<RegistrationView>;

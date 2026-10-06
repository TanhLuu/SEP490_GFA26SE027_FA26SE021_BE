using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;

namespace BizConnect.CompanyMembership.Application.Features.Registrations.Commands.CreateRegistration;

public sealed record CreateRegistrationCommand(RegistrationInput Input) : ICommand<RegistrationView>;

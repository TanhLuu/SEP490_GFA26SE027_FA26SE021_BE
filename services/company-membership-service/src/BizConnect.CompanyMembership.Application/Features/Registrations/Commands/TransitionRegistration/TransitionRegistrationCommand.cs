using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Registrations;
namespace BizConnect.CompanyMembership.Application.Features.Registrations.Commands.TransitionRegistration;
public sealed record TransitionRegistrationCommand(Guid RegistrationId, BusinessRegistrationStatus Target, ReviewCommand Input, bool Admin, bool Resubmit) : ICommand<RegistrationView>;

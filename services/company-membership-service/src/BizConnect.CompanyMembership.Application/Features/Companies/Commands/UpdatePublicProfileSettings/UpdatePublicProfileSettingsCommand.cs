using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.UpdatePublicProfileSettings;
public sealed record UpdatePublicProfileSettingsCommand(Guid CompanyId, PublicProfileSettingsInput Input) : ICommand<Company>;

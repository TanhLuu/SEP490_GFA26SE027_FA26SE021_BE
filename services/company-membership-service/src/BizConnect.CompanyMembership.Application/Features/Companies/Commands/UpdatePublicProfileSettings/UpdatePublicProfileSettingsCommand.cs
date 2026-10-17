using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.UpdatePublicProfileSettings;

public sealed record UpdatePublicProfileSettingsCommand(Guid CompanyId, PublicProfileSettingsInput Input) : ICommand<Company>;

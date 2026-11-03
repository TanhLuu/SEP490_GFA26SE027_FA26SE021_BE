using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Companies;
namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.UpdatePublicProfileSettings;
public sealed record UpdatePublicProfileSettingsCommand(Guid CompanyId, PublicProfileSettingsInput Input) : ICommand<CompanyView>;

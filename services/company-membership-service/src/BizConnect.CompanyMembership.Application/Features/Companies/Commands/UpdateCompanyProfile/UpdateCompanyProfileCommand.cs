using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Companies;
namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.UpdateCompanyProfile;
public sealed record UpdateCompanyProfileCommand(Guid CompanyId, ProfileInput Input) : ICommand<CompanyView>;

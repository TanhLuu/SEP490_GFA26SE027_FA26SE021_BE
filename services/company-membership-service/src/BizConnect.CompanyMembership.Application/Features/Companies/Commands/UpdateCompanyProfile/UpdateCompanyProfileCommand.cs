using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.UpdateCompanyProfile;

public sealed record UpdateCompanyProfileCommand(Guid CompanyId, ProfileInput Input) : ICommand<Company>;

using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.UpdateCompanyProfile;
public sealed record UpdateCompanyProfileCommand(Guid CompanyId, ProfileInput Input) : ICommand<Company>;

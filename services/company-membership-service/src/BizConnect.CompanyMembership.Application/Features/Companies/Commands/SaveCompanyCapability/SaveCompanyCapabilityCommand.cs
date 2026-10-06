using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.SaveCompanyCapability;

public sealed record SaveCompanyCapabilityCommand(Guid CompanyId, Guid? CapabilityId, CapabilityInput Input) : ICommand<CompanyCapability>;

using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.ArchiveCompanyCapability;

public sealed record ArchiveCompanyCapabilityCommand(Guid CompanyId, Guid CapabilityId, VersionCommand Input) : ICommand<CompanyCapability>;

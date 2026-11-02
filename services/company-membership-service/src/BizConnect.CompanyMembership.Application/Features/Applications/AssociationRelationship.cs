using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Applications;
public sealed record AssociationRelationship(Guid TenantId, Guid? MembershipId, string? MembershipStatus, Guid? ApplicationId, string? ApplicationStatus);

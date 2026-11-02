using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Commands.MembershipRestore;
public sealed record MembershipRestoreCommand(Guid tenant, Guid id, VersionCommand input) : IRequest<Membership>;

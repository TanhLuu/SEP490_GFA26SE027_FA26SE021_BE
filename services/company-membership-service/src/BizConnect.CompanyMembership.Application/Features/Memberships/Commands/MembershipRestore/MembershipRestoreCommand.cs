using BizConnect.CompanyMembership.Application.Features.Memberships;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.Memberships.Commands.MembershipRestore;
public sealed record MembershipRestoreCommand(Guid tenant, Guid id, VersionCommand input) : IRequest<MembershipView>;

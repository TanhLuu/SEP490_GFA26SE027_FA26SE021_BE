using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;

namespace BizConnect.CompanyMembership.Application.Features.OrganizationUnits.Queries.ListUnitParticipants;

public sealed record ListUnitParticipantsQuery(Guid TenantId, Guid UnitId, int PageNumber, int PageSize) : IQuery<MembershipPage<UnitParticipation>>;

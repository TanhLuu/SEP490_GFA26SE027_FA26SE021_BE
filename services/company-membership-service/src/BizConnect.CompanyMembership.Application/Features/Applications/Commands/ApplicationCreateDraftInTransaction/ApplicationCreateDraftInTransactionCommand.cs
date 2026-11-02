using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Commands.ApplicationCreateDraftInTransaction;
public sealed record ApplicationCreateDraftInTransactionCommand(Company company, Guid tenantId, Guid? invitationId) : IRequest<MembershipApplicationView>;

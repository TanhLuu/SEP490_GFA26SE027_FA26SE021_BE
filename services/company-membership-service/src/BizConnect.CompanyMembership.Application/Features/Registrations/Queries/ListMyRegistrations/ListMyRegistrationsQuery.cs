using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Registrations;
namespace BizConnect.CompanyMembership.Application.Features.Registrations.Queries.ListMyRegistrations;
// Self-only: the applicant is the authenticated account; there is no account selector.
public sealed record ListMyRegistrationsQuery(BusinessRegistrationStatus? Status, int PageNumber, int PageSize) : IQuery<MyRegistrationPage>;

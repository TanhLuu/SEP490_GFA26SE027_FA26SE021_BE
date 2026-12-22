using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Registrations;
namespace BizConnect.CompanyMembership.Application.Features.Registrations.Queries.ListRegistrations;
public sealed record ListRegistrationsQuery(BusinessRegistrationStatus? Status, string? Search, int PageNumber, int PageSize, bool ReviewOverdue = false) : IQuery<RegistrationPage>;

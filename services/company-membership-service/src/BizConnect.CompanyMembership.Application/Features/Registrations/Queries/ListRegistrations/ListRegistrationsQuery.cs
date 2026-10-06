using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Features.Registrations.Queries.ListRegistrations;

public sealed record ListRegistrationsQuery(BusinessRegistrationStatus? Status, string? Search, int PageNumber, int PageSize) : IQuery<RegistrationPage>;

using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminAssociationRegistrations.Queries.GetPage;

public sealed record GetPageQuery(
    AssociationRegistrationStatus? Status,
    DateTimeOffset? SubmittedFrom,
    DateTimeOffset? SubmittedTo,
    int Page,
    int PageSize) : IQuery<PagedResponse<AssociationRegistrationListItemResponse>>;

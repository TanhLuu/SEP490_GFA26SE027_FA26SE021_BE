using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationRegistrations.Queries.GetById;

public sealed record GetByIdQuery(
    Guid RegistrationId) : IQuery<AssociationRegistrationResponse>;

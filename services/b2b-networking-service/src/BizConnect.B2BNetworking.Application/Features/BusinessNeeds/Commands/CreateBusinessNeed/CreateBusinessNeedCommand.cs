using System.Text.Json;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using MediatR;

using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.CreateBusinessNeed;

public sealed record CreateBusinessNeedCommand(Guid CompanyId, BusinessNeedDetails Details,
    IReadOnlyCollection<Guid> AssociationScopeTenantIds, DateTimeOffset? ExpiresAt = null) : ICommand<BusinessNeedView>;

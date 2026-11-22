using System.Text.Json;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using MediatR;

using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.UpdateBusinessNeed;

public sealed record UpdateBusinessNeedCommand(Guid CompanyId, Guid BusinessNeedId, BusinessNeedDetails Details,
    IReadOnlyCollection<Guid> AssociationScopeTenantIds, long ExpectedVersion, DateTimeOffset? ExpiresAt = null, bool ChangeExpiry = false) : ICommand<BusinessNeedView>;

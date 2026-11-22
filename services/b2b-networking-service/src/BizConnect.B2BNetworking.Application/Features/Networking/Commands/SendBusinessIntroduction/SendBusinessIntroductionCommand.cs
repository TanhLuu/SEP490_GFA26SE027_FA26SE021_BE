using System.Text.Json;
using BizConnect.B2BNetworking.Domain.Entities;
using MediatR;

using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Networking.Commands.SendBusinessIntroduction;

public sealed record SendBusinessIntroductionCommand(Guid CompanyId, Guid TenantId, Guid FromCompanyId, Guid ToCompanyId,
    Guid? BusinessNeedId = null, string? Message = null) : ICommand<IntroductionView>;

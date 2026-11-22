using System.Text.Json;
using MediatR;

using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Networking.Commands.RequestConnection;

public sealed record RequestConnectionCommand(Guid CompanyId, Guid TargetCompanyId, Guid TenantId,
    string SourceType, Guid? SourceRefId = null, string? Reason = null) : ICommand<ConnectionView>;

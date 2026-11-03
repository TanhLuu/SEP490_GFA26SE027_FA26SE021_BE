using BizConnect.B2BNetworking.Application.Common;
using System.Text.Json;
using MediatR;

using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Projections.Commands.UpsertCompanySearchProjection;

// Internal application inputs, not production event contracts or public API DTOs.
public sealed record UpsertCompanySearchProjectionCommand(IntegrationEnvelope Event, Guid CompanyId,
    string DisplayName, string? Description, string? LogoObjectKey,
    string Status, long SourceVersion, DateTimeOffset UpdatedAt) : ICommand<ProjectionResult>;

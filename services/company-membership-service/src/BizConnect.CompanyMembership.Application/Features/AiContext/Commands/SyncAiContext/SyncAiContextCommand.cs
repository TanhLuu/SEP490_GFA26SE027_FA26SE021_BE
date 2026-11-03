using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.AiContext.Commands.SyncAiContext;
public sealed record SyncAiContextCommand(Guid TenantId, int PageNumber, int PageSize, int MaxPages) : ICommand<AiContextSyncResult>, ITenantMutation;

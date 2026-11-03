using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.AiAssistant;
public sealed record AiConversationView(Guid ConversationId, bool IsActive, DateTimeOffset? ExpiresAt = null);

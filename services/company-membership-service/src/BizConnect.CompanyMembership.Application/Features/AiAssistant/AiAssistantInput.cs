using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.AiAssistant;
public sealed record AiAssistantInput([Required, MinLength(1)] string Message, [Required] Guid ClientRequestId,
    [MaxLength(5)] IReadOnlyList<Guid>? DocumentIds = null);

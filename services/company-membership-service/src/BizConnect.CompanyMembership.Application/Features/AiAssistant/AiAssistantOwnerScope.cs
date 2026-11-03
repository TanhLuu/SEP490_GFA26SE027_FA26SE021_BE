using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.AiAssistant;
// Internal only. Created AFTER OwnerAsync and active membership checks, never HTTP input.
public sealed record AiAssistantOwnerScope(Guid CompanyId);

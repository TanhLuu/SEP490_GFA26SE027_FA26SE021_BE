using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Knowledge;
public sealed record AiPolicyView(string Disclaimer, string NoEvidenceMessage, bool Inherited, long? Version);

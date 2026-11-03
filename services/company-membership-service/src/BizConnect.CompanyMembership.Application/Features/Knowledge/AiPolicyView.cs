using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Knowledge;
public sealed record AiPolicyView(string Disclaimer, string NoEvidenceMessage, bool Inherited, long? Version);

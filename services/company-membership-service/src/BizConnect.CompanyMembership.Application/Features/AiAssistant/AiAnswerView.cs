using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.AiAssistant;
public sealed record AiAnswerView(Guid? ExecutionId, string Status, string? Content, bool Duplicate, int? RetrievedChunkCount, IReadOnlyList<AiCitationView>? Citations = null, string? Disclaimer = null, bool NoEvidence = false);

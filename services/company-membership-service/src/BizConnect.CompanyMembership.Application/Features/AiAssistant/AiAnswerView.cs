using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.AiAssistant;
public sealed record AiAnswerView(Guid? ExecutionId, string Status, string? Content, bool Duplicate, int? RetrievedChunkCount, IReadOnlyList<AiCitationView>? Citations = null, string? Disclaimer = null, bool NoEvidence = false, AiDocumentReadCoverage? ReadCoverage = null);

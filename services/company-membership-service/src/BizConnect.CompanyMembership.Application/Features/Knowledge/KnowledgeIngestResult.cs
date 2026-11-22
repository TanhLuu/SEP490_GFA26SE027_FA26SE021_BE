using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Knowledge;
public sealed record KnowledgeIngestResult(int ExtractedCharacterCount, int? PageCount, string DetectedFileType);

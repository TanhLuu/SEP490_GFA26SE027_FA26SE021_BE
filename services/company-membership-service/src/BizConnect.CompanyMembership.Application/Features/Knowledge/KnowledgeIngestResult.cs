using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Knowledge;
public sealed record KnowledgeIngestResult(int ExtractedCharacterCount, int? PageCount, string DetectedFileType);

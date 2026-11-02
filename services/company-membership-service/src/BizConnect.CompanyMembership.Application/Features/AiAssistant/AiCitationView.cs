using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.AiAssistant;
public sealed record AiCitationView(string SourceType, string ExternalSourceId, string ExternalDocumentId, string? Title, string Excerpt, double Score, string SourceVersion);

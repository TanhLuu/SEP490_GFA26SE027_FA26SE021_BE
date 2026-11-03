using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Documents;
public sealed record AssociationDocumentType(string Code, string Name, string? Description, bool Required);

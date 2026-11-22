using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Documents;
namespace BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeAssociationTypes;
public sealed record DocumentTypeAssociationTypesCommand() : IRequest<IReadOnlyList<AssociationDocumentType>>;

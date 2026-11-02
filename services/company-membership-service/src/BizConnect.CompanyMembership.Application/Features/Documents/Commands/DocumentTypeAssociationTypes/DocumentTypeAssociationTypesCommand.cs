using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeAssociationTypes;
public sealed record DocumentTypeAssociationTypesCommand() : IRequest<IReadOnlyList<AssociationDocumentType>>;

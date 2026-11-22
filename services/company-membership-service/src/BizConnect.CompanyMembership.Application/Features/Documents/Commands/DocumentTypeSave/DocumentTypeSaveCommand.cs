using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Documents;
namespace BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeSave;
public sealed record DocumentTypeSaveCommand(Guid? id, DocumentTypeInput input) : IRequest<RegistrationDocumentTypeView>;

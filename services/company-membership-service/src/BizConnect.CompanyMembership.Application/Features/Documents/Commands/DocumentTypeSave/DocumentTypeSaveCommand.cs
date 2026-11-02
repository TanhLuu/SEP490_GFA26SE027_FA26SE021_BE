using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeSave;
public sealed record DocumentTypeSaveCommand(Guid? id, DocumentTypeInput input) : IRequest<RegistrationDocumentType>;

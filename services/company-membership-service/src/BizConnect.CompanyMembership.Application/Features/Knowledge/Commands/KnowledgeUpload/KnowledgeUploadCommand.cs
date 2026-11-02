using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeUpload;
public sealed record KnowledgeUploadCommand(Guid tenant, Guid? document, long? version, string title, string filename, string contentType, long bytes, Stream stream) : IRequest<AssociationKnowledgeDocument>;

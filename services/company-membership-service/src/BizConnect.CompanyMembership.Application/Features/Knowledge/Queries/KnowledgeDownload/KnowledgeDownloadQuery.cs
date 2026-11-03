using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeDownload;
public sealed record KnowledgeDownloadQuery(Guid tenant, Guid document) : IRequest<KnowledgeFileDownload>;

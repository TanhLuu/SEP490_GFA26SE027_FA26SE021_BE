using System.ComponentModel.DataAnnotations;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Knowledge;
namespace BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeDownload;
public sealed record KnowledgeDownloadQuery(Guid tenant, Guid document) : IRequest<KnowledgeFileDownload>;

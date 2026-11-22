using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Knowledge;
public sealed record KnowledgeFileDownload(byte[] Content, string ContentType, string FileName);

using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Documents;
public sealed record DocumentDownload(byte[] Bytes, string ContentType, string FileName);

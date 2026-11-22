using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Documents;
public sealed record StoredDocument(string ObjectKey, string ContentType, string ChecksumSha256);

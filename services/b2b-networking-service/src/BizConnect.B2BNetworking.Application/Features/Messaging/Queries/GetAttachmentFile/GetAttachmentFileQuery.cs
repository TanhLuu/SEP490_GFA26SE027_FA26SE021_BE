using MediatR;
using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Messaging.Queries.GetAttachmentFile;

public sealed record GetAttachmentFileQuery(Guid CompanyId, Guid AttachmentId) : IQuery<AttachmentFile>;

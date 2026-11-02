using System.Buffers.Binary;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.Storage;
using Microsoft.Extensions.Logging;
using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.TenantWorkspace.TenantBrandingImageRules;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.UploadBrandingImage;
public sealed record UploadBrandingImageCommand(Guid TenantId, bool Favicon, byte[] Content, DateTimeOffset? ExpectedUpdatedAt) : ICommand<TenantBrandingResponse>;

using System.Buffers.Binary;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.Storage;
using Microsoft.Extensions.Logging;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
public sealed record TenantBrandingImage(byte[] Content, string ContentType, string Checksum);

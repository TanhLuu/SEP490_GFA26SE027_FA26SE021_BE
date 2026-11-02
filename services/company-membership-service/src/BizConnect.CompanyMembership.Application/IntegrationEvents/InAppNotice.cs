using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.IntegrationEvents;
/// <summary>In-app notification request accepted by Notification (topic codes are owned by Notification's catalog).</summary>
public sealed record InAppNotice(Guid EventId, string TopicCode, Guid? TenantId, string Title, string Body, string ObjectType, Guid ObjectId, IReadOnlyList<Guid> RecipientAccountIds);

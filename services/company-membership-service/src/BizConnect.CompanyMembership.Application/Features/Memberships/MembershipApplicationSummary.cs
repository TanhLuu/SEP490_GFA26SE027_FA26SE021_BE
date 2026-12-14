using System.Text.Json.Serialization;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships;
public sealed record MembershipApplicationSummary([property: JsonIgnore] MembershipApplication Record, string? CompanyName)
{
    public Guid ApplicationId => Record.ApplicationId;
    public Guid TenantId => Record.TenantId;
    public Guid CompanyId => Record.CompanyId;
    public Guid? InvitationId => Record.InvitationId;
    public MembershipApplicationStatus Status => Record.Status;
    public Guid SubmittedByAccountId => Record.SubmittedByAccountId;
    public DateTimeOffset? SubmittedAt => Record.SubmittedAt;
    public DateTimeOffset? ExpiresAt => Record.ExpiresAt;
    public Guid? ReviewedByAccountId => Record.ReviewedByAccountId;
    public DateTimeOffset? ReviewedAt => Record.ReviewedAt;
    public string? DecisionReason => Record.DecisionReason;
    public DateTimeOffset CreatedAt => Record.CreatedAt;
    public DateTimeOffset UpdatedAt => Record.UpdatedAt;
    public long Version => Record.Version;
}

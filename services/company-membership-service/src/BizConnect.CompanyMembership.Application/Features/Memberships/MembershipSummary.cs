using System.Text.Json.Serialization;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships;
/// <summary>UnderReverification: the platform asked the company for documents again; CompanySuspended: the platform suspended the
/// company itself, whatever its membership says. No reason or documents are exposed.</summary>
public sealed record MembershipSummary([property: JsonIgnore] Membership Record, string? CompanyName, string? PackageName = null, bool UnderReverification = false, DateTimeOffset? CurrentTermStartsAt = null, DateTimeOffset? CurrentTermEndsAt = null, bool CompanySuspended = false)
{
    public Guid MembershipId => Record.MembershipId;
    public Guid TenantId => Record.TenantId;
    public Guid CompanyId => Record.CompanyId;
    public Guid? PackageId => Record.PackageId;
    public MembershipSourceType SourceType => Record.SourceType;
    public Guid? SourceId => Record.SourceId;
    public MembershipStatus Status => Record.Status;
    public DateTimeOffset? StartsAt => Record.StartsAt;
    public DateTimeOffset? EndsAt => Record.EndsAt;
    public DateTimeOffset? ActivatedAt => Record.ActivatedAt;
    public Guid? BillingInvoiceId => Record.BillingInvoiceId;
    public DateTimeOffset CreatedAt => Record.CreatedAt;
    public DateTimeOffset UpdatedAt => Record.UpdatedAt;
    public long Version => Record.Version;
}

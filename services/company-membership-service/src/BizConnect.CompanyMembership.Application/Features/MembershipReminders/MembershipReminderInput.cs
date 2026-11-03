using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipReminders;
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record MembershipReminderInput([Required] int[]? DaysBefore, [Required, Range(0, long.MaxValue)] long? Version);

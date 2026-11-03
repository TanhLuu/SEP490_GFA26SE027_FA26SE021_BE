using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipReminders;
public sealed record MembershipReminderView(int[] DaysBefore, long Version, bool IsDefault);

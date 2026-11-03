using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipReminders;
namespace BizConnect.CompanyMembership.Application.Features.MembershipReminders.Queries.ReminderGet;
public sealed record ReminderGetQuery(Guid tenantId) : IRequest<MembershipReminderView>;

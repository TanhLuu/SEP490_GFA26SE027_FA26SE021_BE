using BizConnect.CompanyMembership.Domain.Entities;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipReminders.Queries.ReminderGet;
public sealed record ReminderGetQuery(Guid tenantId) : IRequest<MembershipReminderView>;

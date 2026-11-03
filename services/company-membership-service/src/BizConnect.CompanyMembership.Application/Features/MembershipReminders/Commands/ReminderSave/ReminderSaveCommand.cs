using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.MembershipReminders;
namespace BizConnect.CompanyMembership.Application.Features.MembershipReminders.Commands.ReminderSave;
public sealed record ReminderSaveCommand(Guid tenantId, MembershipReminderInput input) : IRequest<MembershipReminderView>;

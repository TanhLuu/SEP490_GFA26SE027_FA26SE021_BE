using BizConnect.CompanyMembership.Domain.Entities;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipReminders.Commands.ReminderSave;
public sealed record ReminderSaveCommand(Guid tenantId, MembershipReminderInput input) : IRequest<MembershipReminderView>;

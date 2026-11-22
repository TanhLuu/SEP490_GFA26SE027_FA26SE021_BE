using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipNotices.Commands.QueueVerificationReminders;
public sealed record QueueVerificationRemindersCommand : IRequest<int>;

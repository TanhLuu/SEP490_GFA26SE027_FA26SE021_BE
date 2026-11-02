using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipNotices.Commands.QueueRenewalReminders;
public sealed record QueueRenewalRemindersCommand : IRequest<int>;

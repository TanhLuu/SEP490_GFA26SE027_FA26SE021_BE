using MediatR;


namespace BizConnect.PlatformTenant.Application.Features.BillingInbox.Commands.ProcessBillingInbox;
public sealed record ProcessBillingInboxCommand(string Payload) : IRequest;

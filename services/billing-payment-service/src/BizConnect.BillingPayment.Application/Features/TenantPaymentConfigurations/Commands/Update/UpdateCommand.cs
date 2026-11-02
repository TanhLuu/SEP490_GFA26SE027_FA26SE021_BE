using BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;

namespace BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Commands.Update;
public sealed record UpdateCommand(Guid TenantId, Guid Id, TenantConfigurationUpdate Input) : ICommand<TenantConfigurationView>, ITenantMutation;

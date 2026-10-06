using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Configuration;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Commands.Create;

public sealed record CreateCommand(
    TenantConfigurationCreate Input) : ICommand<TenantConfigurationView>;

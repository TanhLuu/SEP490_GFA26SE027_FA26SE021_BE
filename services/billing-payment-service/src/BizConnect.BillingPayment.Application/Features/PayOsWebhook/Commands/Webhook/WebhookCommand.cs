using System.Text.Json;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.PayOsWebhook.Commands.Webhook;

/// <summary>PayOS payment webhook: the signed `data` object and its signature (the raw body is never persisted).</summary>
public sealed record WebhookCommand(JsonElement Data, string Signature) : ICommand<Unit>
{
    public override string ToString() => "WebhookCommand { [REDACTED] }";
}

using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using MediatR;
using System.Text.Json;

namespace BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments.Queries.Invoice;

public sealed record InvoiceQuery(
    Guid RegistrationId) : IQuery<JsonElement>;

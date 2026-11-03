using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using System.Text.Json;

namespace BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments.Queries.GetInitialPaymentInvoice;
public sealed record GetInitialPaymentInvoiceQuery(Guid RegistrationId) : IQuery<JsonElement>;

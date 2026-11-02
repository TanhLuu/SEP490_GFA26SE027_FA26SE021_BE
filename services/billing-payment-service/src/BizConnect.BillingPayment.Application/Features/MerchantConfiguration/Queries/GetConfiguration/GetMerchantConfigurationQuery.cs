using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Common;
using System.Text.RegularExpressions;
using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.MerchantConfiguration.Queries.GetConfiguration;
public sealed record GetMerchantConfigurationQuery(Guid ChannelId, Guid? TenantId) : IRequest<MerchantConfigurationView>;

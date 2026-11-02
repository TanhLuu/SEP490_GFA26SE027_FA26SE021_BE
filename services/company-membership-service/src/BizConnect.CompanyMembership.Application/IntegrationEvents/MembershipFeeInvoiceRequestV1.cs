using System.Text.Json;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.IntegrationEvents;
// Trusted Company-to-Billing contract. Public clients never supply the amount;
// new purchases resolve it from the persisted immutable package version.
/// <summary>Amount is the package version price; a promotion is sent as DiscountAmount (with its name and id) and Billing

/// invoices Amount - DiscountAmount.</summary>
public sealed record MembershipFeeInvoiceRequestV1(Guid MembershipFeeObligationId, Guid TenantId, Guid CompanyId, Guid MembershipPackageId, DateTimeOffset DueAt, Guid? PackageVersionId = null, decimal? Amount = null, string? BillingCycle = null, decimal? DiscountAmount = null, string? DiscountDescription = null, Guid? PromotionId = null);

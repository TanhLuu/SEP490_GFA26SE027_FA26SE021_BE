using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Commands.RetryMembershipInvoice;

public sealed record RetryMembershipInvoiceCommand(Guid TenantId, Guid MembershipId, VersionCommand Input) : ICommand<MembershipInvoiceResult>;

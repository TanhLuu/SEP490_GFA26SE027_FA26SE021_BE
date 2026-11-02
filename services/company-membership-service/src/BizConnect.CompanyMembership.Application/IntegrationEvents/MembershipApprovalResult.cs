using System.Text.Json;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.IntegrationEvents;
public sealed record MembershipApprovalResult(MembershipApplication Application, Membership Membership, string InvoiceProvisioningStatus);

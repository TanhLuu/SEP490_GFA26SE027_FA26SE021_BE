using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Companies;
namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
/// <param name="PriorMembership">Association view only: how the company's earlier membership in this association ended.</param>
public sealed record MembershipApplicationView(MembershipApplication Application, ReviewCompany Company, ApprovedBusinessRegistration? ApprovedBusinessRegistration = null, PriorMembership? PriorMembership = null);

/// <summary>The company was a member before: it left (LEFT) or the association ended it (TERMINATED), possibly while suspended.</summary>
public sealed record PriorMembership(string Ending, DateTimeOffset EndedAt, string? Reason, DateTimeOffset JoinedAt, DateTimeOffset? SuspendedAt = null, string? SuspensionReason = null);

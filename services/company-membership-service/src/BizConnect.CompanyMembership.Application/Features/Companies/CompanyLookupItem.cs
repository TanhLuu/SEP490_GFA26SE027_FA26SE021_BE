using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies;
/// <summary>Minimal identification of an ACTIVE company for Association membership invitation. OwnerEmail is masked

/// (ab***@domain) unless the search term is that exact address, so lookups cannot harvest emails.

/// Relationship with the association: MEMBER (any membership not ended, an expired one included), APPLIED (join request waiting for review), INVITED (open invitation) or null.</summary>
public sealed record CompanyLookupItem(Guid CompanyId, string DisplayName, string? OwnerEmail = null, string? Relationship = null);

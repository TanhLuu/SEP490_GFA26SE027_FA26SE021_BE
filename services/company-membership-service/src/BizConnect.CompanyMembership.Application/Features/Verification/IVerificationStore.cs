using System.Linq.Expressions;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Features.Verification;
public interface IVerificationStore
{
    /// <summary>Platform verification queue. No status: every open case (every case of one company when it is given).

    /// Search: company name, or an exact tax id. Review: only cases the owner has submitted for a decision.</summary>
    Task<VerificationCasePage> VerificationCasesAsync(VerificationCaseKind? kind, VerificationCaseStatus? status, bool overdue, string? search, DateTimeOffset now, int page, int pageSize, CancellationToken ct, Guid? companyId = null, bool review = false, DateTimeOffset? submittedBefore = null);
}

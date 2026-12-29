using MediatR;

namespace BizConnect.B2BNetworking.Application.Common;

public interface ICompanyAuthority
{
    Task<bool> RefreshAsync(Guid company, CancellationToken ct);
    /// <summary>Copies the current companies: those of one association, or every company when it is null.</summary>
    Task RefreshDirectoryAsync(Guid? tenant, CancellationToken ct);
}

using MediatR;

namespace BizConnect.B2BNetworking.Application.Common;

public interface ICompanyAuthority
{
    Task<bool> RefreshAsync(Guid company, CancellationToken ct);
    Task RefreshDirectoryAsync(CancellationToken ct);
}

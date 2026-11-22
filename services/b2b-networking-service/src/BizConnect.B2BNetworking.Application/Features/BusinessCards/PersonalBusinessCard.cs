using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.BusinessCards;

public interface IBusinessCardOwnerProfile { Task<string> NameAsync(Guid accountId, CancellationToken ct); }

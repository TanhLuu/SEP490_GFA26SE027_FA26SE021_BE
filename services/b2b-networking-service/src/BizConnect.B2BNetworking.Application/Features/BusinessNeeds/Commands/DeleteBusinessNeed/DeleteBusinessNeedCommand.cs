using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.DeleteBusinessNeed;

/// <summary>The owner deletes a draft post; published posts are closed instead.</summary>
public sealed record DeleteBusinessNeedCommand(Guid CompanyId, Guid BusinessNeedId, long ExpectedVersion) : ICommand;

using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Authorization.Queries.GetSupportRecipients;

/// <summary>Who to notify on one side of a support conversation: SA = platform Super Admins, AA = the association's administrators.</summary>
public sealed record GetSupportRecipientsQuery(string Side, Guid? TenantId) : IQuery<Guid[]>;

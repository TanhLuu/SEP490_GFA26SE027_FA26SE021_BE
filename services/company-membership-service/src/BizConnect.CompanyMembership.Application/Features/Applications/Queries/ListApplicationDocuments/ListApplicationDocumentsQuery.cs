using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListApplicationDocuments;

public sealed record ListApplicationDocumentsQuery(Guid ApplicationId) : IQuery<IReadOnlyList<MembershipApplicationDocument>>;

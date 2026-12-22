using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.CompanyOwners.Queries.CompanyApplicant;

public sealed record CompanyApplicantQuery(Guid AccountId) : IQuery<CompanyApplicantContact>;

using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeLimits;
public sealed record KnowledgeLimitsQuery(Guid tenant) : IRequest<object>;

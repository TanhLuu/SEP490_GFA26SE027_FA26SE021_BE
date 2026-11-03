using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies;
public sealed record IndustryView(Guid IndustryId, string Code, string Name);

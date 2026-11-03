using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Common;
public sealed record IamRole(string Code, string Type);

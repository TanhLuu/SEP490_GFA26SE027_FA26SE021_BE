using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Common;
public sealed record VerifiedAccount(Guid AccountId, bool EmailVerified);

using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification;
public sealed record VerificationQueueCounts(int Submitted, int UnderReview, int AwaitingOwner, int Overdue);

using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Community;
public sealed record TargetValidation(string Type, Guid Id, bool IsValid);

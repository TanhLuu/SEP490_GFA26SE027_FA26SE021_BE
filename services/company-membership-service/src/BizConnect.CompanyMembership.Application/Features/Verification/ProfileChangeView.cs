using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification;
public sealed record ProfileChangeView(Guid ChangeId, string Field, string? OldValue, string? NewValue, ProfileChangeSource Source, Guid? CaseId, DateTimeOffset ChangedAt);

using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Common;
public sealed record MembershipPage<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);

using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Documents.Queries.DocumentTypeList;
public sealed record DocumentTypeListQuery(string? search, ActiveStatus? status, int page, int size, string? audience = null) : IRequest<MembershipPage<RegistrationDocumentType>>;

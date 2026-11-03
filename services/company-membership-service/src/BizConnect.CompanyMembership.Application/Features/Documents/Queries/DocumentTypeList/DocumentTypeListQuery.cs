using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.Documents.Queries.DocumentTypeList;
public sealed record DocumentTypeListQuery(string? search, ActiveStatus? status, int page, int size, string? audience = null) : IRequest<MembershipPage<RegistrationDocumentTypeView>>;

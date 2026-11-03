using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeDelete;
public sealed record DocumentTypeDeleteCommand(Guid id, VersionCommand input) : IRequest;

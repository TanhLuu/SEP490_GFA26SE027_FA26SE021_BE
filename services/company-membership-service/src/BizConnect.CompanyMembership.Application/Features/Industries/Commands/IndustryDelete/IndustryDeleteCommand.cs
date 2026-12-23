using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Industries.Commands.IndustryDelete;
public sealed record IndustryDeleteCommand(Guid id, string? version) : IRequest;
